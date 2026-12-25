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

        /// <summary>Who wrote it last — from the audit fields every entity already carries.</summary>
        public string? MarkedBy { get; init; }

        /// <summary>The address a QR confirmation came from; null for a row a TA wrote.</summary>
        public string? CheckInIp { get; init; }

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
            .SectionEnrollments.Where(x => x.SectionId == session.SectionId)
            .Select(x => new
            {
                x.StudentId,
                x.Student.Name,
                x.Student.UniversityCode,
            })
            .ToListAsync(ct);

        var records = await context
            .AttendanceRecords.AsNoTracking()
            .Where(x => x.ActualSectionSessionId == session.Id)
            .ToDictionaryAsync(x => x.StudentId, ct);

        var offeringId = session.Section.CourseOfferingId;
        var studentIds = roster
            .Select(x => x.StudentId)
            .Concat(records.Keys)
            .Distinct()
            .ToList();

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

        var markerIds = records
            .Values.Select(r => r.UpdatedBy ?? r.CreatedBy)
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();
        var markers = await context
            .Users.Where(u => markerIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Name, ct);

        Response Row(Guid studentId, string name, string? code, AttendanceRecord? rec, bool guest)
        {
            stats.TryGetValue(studentId, out var s);
            var marker = rec is null ? null : rec.UpdatedBy ?? rec.CreatedBy;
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
                MarkedAt = rec?.UpdatedAt ?? rec?.CreatedAt,
                MarkedBy = marker is null ? null : markers.GetValueOrDefault(marker.Value),
                CheckInIp = rec?.CheckInIp,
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

        // Enrolled guests who are not members of this section.
        var rosterIds = roster.Select(x => x.StudentId).ToHashSet();
        var guests = await context
            .AttendanceRecords.Where(x =>
                x.ActualSectionSessionId == session.Id && !rosterIds.Contains(x.StudentId)
            )
            .Select(x => new
            {
                x.StudentId,
                x.Student.Name,
                x.Student.UniversityCode,
            })
            .ToListAsync(ct);

        foreach (var g in guests)
            result.Add(Row(g.StudentId, g.Name, g.UniversityCode, records[g.StudentId], true));

        return result.OrderBy(x => x.Name).ToList();
    }
}
