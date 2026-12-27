using Application.Authentication;
using Application.Common.Attendance;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Attendance;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Attendance.Attendance;

public sealed class GetSessionAttendance(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetSessionAttendance.Query, List<GetSessionAttendance.Response>>
{
    public sealed record Query(Guid SessionId) : IResultRequest<List<Response>>;

    /// <summary>Only the columns the sheet draws; the row itself carries far more.</summary>
    public sealed record RecordView(
        Guid StudentId,
        AttendanceStatus Status,
        string? ExcusedReason,
        string? CheckInIp,
        DateTimeOffset? MarkedAt,
        Guid? MarkerId,
        DateTimeOffset? CheckedInAt,
        AttendanceSource Source
    );

    public sealed record Response
    {
        public required Guid StudentId { get; init; }
        public required string Name { get; init; }
        public string? UniversityCode { get; init; }
        public AttendanceStatus? Status { get; init; }
        public required bool IsGuest { get; init; }
        public string? ExcusedReason { get; init; }

        /// <summary>Course-wide marked sessions for this student (the warning's denominator).</summary>
        public int Marked { get; init; }

        /// <summary>Course-wide absences — the only status that lowers the rate.</summary>
        public int Absent { get; init; }

        /// <summary>
        /// Course-wide attendance rate, the same number the warning and the risk list use. A
        /// TA deciding whether to excuse an absence needs the whole picture, not this session.
        /// </summary>
        public int Rate { get; init; }

        /// <summary>When this session's row was last written; null while unmarked.</summary>
        public DateTimeOffset? MarkedAt { get; init; }

        /// <summary>Who set the mark that stands. A student's scan does not replace this.</summary>
        public string? MarkedBy { get; init; }

        /// <summary>When the student confirmed from their own phone; null if they did not.</summary>
        public DateTimeOffset? ConfirmedAt { get; init; }

        /// <summary>The address a QR confirmation came from; null for a row a TA wrote.</summary>
        public string? CheckInIp { get; init; }

        /// <summary>
        /// Who put the row on the sheet: the TA's own marking, or the student's phone. The badge
        /// in the sheet draws from this, and so does anything that has to tell the two apart.
        /// </summary>
        public AttendanceSource? Source { get; init; }

        /// <summary>
        /// True when another student on this sheet confirmed from the same address. Detection,
        /// not a verdict: a shared phone, a lab behind one NAT and a forwarded code all look
        /// the same from here, and the TA is the one who knows which it is.
        /// </summary>
        public bool SharesCheckInIp { get; init; }
    };

    public async Task<Result<List<Response>>> Handle(Query query, CancellationToken ct = default)
    {
        var session = await context.ActualSectionSessions.AccessibleSessionAsync(
            userContext,
            query.SessionId,
            ct
        );
        if (session is null)
            return Domain.Modules.Identity.User.Errors.Forbidden();

        var roster = await context
            .SectionEnrollments.AsNoTracking()
            .Where(x => x.SectionId == session.SectionId)
            .Select(x => new
            {
                x.StudentId,
                x.Student.Name,
                x.Student.UniversityCode,
            })
            .ToListAsync(ct);

        // Only the columns the sheet draws. Loading whole entities here cost a full column set
        // per student for four fields, on a request the TA's screen polls.
        var records = await context
            .AttendanceRecords.AsNoTracking()
            .Where(x => x.ActualSectionSessionId == session.Id)
            .Select(x => new RecordView(
                x.StudentId,
                x.Status,
                x.ExcusedReason,
                x.CheckInIp,
                x.UpdatedAt ?? x.CreatedAt,
                x.UpdatedBy ?? x.CreatedBy,
                x.CheckedInAt,
                x.Source
            ))
            .ToDictionaryAsync(x => x.StudentId, ct);

        var offeringId = session.Section.CourseOfferingId;
        var rosterIds = roster.Select(x => x.StudentId).ToHashSet();
        var studentIds = rosterIds.Concat(records.Keys).ToList();

        // The rate beside a name is the course-wide one the warning uses: a student's
        // attendance is judged once per course, however many sections they sit in.
        var stats = await context
            .AttendanceRecords.Countable()
            .Where(r =>
                r.Session.Section.CourseOfferingId == offeringId
                && studentIds.Contains(r.StudentId)
            )
            .GroupBy(r => r.StudentId)
            .Select(g => new
            {
                StudentId = g.Key,
                Marked = g.Count(),
                Attended = g.Count(x =>
                    x.Status == AttendanceStatus.Present
                    || x.Status == AttendanceStatus.Late
                    || x.Status == AttendanceStatus.Excused
                ),
                Absent = g.Count(x => x.Status == AttendanceStatus.Absent),
            })
            .ToDictionaryAsync(x => x.StudentId, ct);

        var ipGroups = records
            .Values.Where(r => !string.IsNullOrWhiteSpace(r.CheckInIp))
            .GroupBy(r => r.CheckInIp!)
            .ToDictionary(g => g.Key, g => g.Count());

        // One lookup covers both names the sheet needs: who wrote each row, and the guests who
        // are not on the roster. Two queries here was one round trip too many per refresh.
        var guestIds = records.Keys.Where(id => !rosterIds.Contains(id)).ToList();
        var nameIds = records
            .Values.Select(r => r.MarkerId)
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Concat(guestIds)
            .Distinct()
            .ToList();

        var names =
            nameIds.Count == 0
                ? new Dictionary<Guid, (string? Name, string? Code)>()
                : (
                    await context
                        .Users.AsNoTracking()
                        .Where(u => nameIds.Contains(u.Id))
                        .Select(u => new
                        {
                            u.Id,
                            u.Name,
                            u.UniversityCode,
                        })
                        .ToListAsync(ct)
                ).ToDictionary(u => u.Id, u => (Name: u.Name, Code: u.UniversityCode));

        Response Row(
            Guid studentId,
            string name,
            string? code,
            RecordView? rec,
            bool guest
        )
        {
            stats.TryGetValue(studentId, out var s);
            return new Response
            {
                StudentId = studentId,
                Name = name,
                UniversityCode = code,
                Status = rec?.Status,
                IsGuest = guest,
                ExcusedReason = rec?.ExcusedReason,
                Marked = s?.Marked ?? 0,
                Absent = s?.Absent ?? 0,
                Rate = AttendancePolicy.AttendancePercent(s?.Attended ?? 0, s?.Marked ?? 0),
                MarkedAt = rec?.MarkedAt,
                MarkedBy =
                    rec?.MarkerId is { } marker && names.TryGetValue(marker, out var m)
                        ? m.Name
                        : null,
                ConfirmedAt = rec?.CheckedInAt,
                CheckInIp = rec?.CheckInIp,
                Source = rec?.Source,
                SharesCheckInIp =
                    rec?.CheckInIp is { Length: > 0 } ip && ipGroups.GetValueOrDefault(ip) > 1,
            };
        }

        var result = roster
            .Select(s =>
            {
                records.TryGetValue(s.StudentId, out var r);
                return Row(s.StudentId, s.Name, s.UniversityCode, r, false);
            })
            .ToList();

        // Enrolled guests who are not members of this section, already in the record set.
        foreach (var guestId in guestIds)
        {
            var guest = names.GetValueOrDefault(guestId);
            result.Add(Row(guestId, guest.Name ?? string.Empty, guest.Code, records[guestId], true));
        }

        return result.OrderBy(x => x.Name).ToList();
    }
}
