using System.Globalization;
using Application.Authentication;
using Application.Common;
using Application.Common.Academic;
using Application.Common.Attendance;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Application.Services.Reports;
using Domain.Common;
using Domain.Modules.Attendance;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Attendance.Attendance;

/// <summary>
/// The section's whole-term attendance sheet: one row per student, one column per session held.
/// </summary>
/// <remarks>
/// Until now a TA could print one session at a time, or the faculty-wide warning list. Neither is
/// the sheet a department asks for at the end of term, which is the section's own record: who is
/// enrolled, which sessions were held, who missed what, and where each student stands against the
/// term's teaching weeks. Thirteen stapled session printouts are not that document, so this
/// assembles it from the same records the session sheet reads.
/// </remarks>
public sealed class ExportSectionSheet(
    IAppDbContext context,
    IUserContext userContext,
    IPdfService pdf,
    IExcelService excel,
    AttendanceSettingsStore settingsStore
) : IResultRequestHandler<ExportSectionSheet.Query, FileDownloadResult>
{
    public enum ReportFormat
    {
        Pdf = 1,
        Excel = 2,
    }

    public sealed record Query(Guid SectionId, ReportFormat Format)
        : IResultRequest<FileDownloadResult>;

    public async Task<Result<FileDownloadResult>> Handle(
        Query query,
        CancellationToken ct = default
    )
    {
        var section = await context
            .Sections.AsNoTracking()
            .Where(s => s.Id == query.SectionId)
            .Select(s => new
            {
                s.Id,
                s.SectionNumber,
                s.MaxCapacity,
                CourseTitle = s.CourseOffering.Course.Title,
                CourseCode = s.CourseOffering.Course.Code,
            })
            .SingleOrDefaultAsync(ct);

        if (section is null)
            return Domain.Modules.Identity.User.Errors.Forbidden();

        // The same rule as every other section-scoped read: TeachingSectionIds returns null for
        // an unrestricted reader (an admin), and the sections a TA teaches or leads otherwise.
        var scope = context.TeachingSectionIds(userContext);
        if (scope is not null && !await scope.AnyAsync(id => id == query.SectionId, ct))
            return Domain.Modules.Identity.User.Errors.Forbidden();

        var sessions = await context
            .ActualSectionSessions.AsNoTracking()
            .Where(s => s.SectionId == query.SectionId)
            .OrderBy(s => s.Date)
            .Select(s => new
            {
                s.Id,
                s.WeekNumber,
                s.Date,
                s.AttendanceClosedAt,
                TaName = s.EffectiveTA.Name,
            })
            .ToListAsync(ct);

        var roster = await context
            .SectionEnrollments.AsNoTracking()
            .Where(x => x.SectionId == query.SectionId)
            .Select(x => new
            {
                x.StudentId,
                x.Student.Name,
                x.Student.UniversityCode,
            })
            .OrderBy(x => x.Name)
            .ToListAsync(ct);

        var sessionIds = sessions.Select(s => s.Id).ToList();
        var records = await context
            .AttendanceRecords.AsNoTracking()
            .Where(r => sessionIds.Contains(r.ActualSectionSessionId))
            .Select(r => new
            {
                r.ActualSectionSessionId,
                r.StudentId,
                r.Status,
            })
            .ToListAsync(ct);

        var byCell = records
            .GroupBy(r => (r.ActualSectionSessionId, r.StudentId))
            .ToDictionary(g => g.Key, g => g.First().Status);

        var teachingWeeks = await context.ForSectionsAsync([query.SectionId], ct);
        var settings = await settingsStore.GetAsync(ct);

        // The rate rule counts a mark only once its session is signed off, so the sheet's totals
        // count the same way: a column for an unapproved session is still printed (the mark is
        // real) but carries a star, and the header says how many sessions are approved.
        var approvedCount = sessions.Count(s => s.AttendanceClosedAt is not null);
        var approvedIds = sessions
            .Where(s => s.AttendanceClosedAt is not null)
            .Select(s => s.Id)
            .ToHashSet();

        var headers = new List<string> { "الطالب", "الكود" };
        // Date only: a week number and a date in one narrow cell flips order on paper, and the
        // dates already line up with the timetable the department reads. The star marks a session
        // whose attendance is not signed off yet, which is what keeps it out of the percentage.
        // A 21-session term does not fit "dd/MM" on a landscape page next to the name and the
        // totals, so past sixteen columns the date is stacked: day over month in the same narrow
        // column, which keeps every date readable without dropping a session or a name.
        var stackedDates = sessions.Count > 16;
        headers.AddRange(
            sessions.Select(s =>
                (
                    stackedDates
                        ? s.Date.ToString("dd", CultureInfo.InvariantCulture)
                            + "\n"
                            + s.Date.ToString("MM", CultureInfo.InvariantCulture)
                        : s.Date.ToString("dd/MM", CultureInfo.InvariantCulture)
                ) + (s.AttendanceClosedAt is null ? "*" : string.Empty)
            )
        );
        headers.AddRange(["حضر", "غاب", "غياب %", "الحالة"]);

        var rows = new List<IReadOnlyList<string?>>(roster.Count);
        foreach (var student in roster)
        {
            var row = new List<string?>(headers.Count) { student.Name, student.UniversityCode };
            var present = 0;
            var absent = 0;

            foreach (var session in sessions)
            {
                var status = byCell.TryGetValue((session.Id, student.StudentId), out var s)
                    ? s
                    : (AttendanceStatus?)null;
                // Only a signed-off session counts, exactly like the student's own card.
                if (approvedIds.Contains(session.Id))
                {
                    if (status is AttendanceStatus.Present or AttendanceStatus.Late)
                        present++;
                    if (status is AttendanceStatus.Absent)
                        absent++;
                }
                row.Add(Symbol(status));
            }

            var absentPercent = TermWeeks.AbsencePercent(absent, teachingWeeks, present + absent);
            row.Add(present.ToString(CultureInfo.InvariantCulture));
            row.Add(absent.ToString(CultureInfo.InvariantCulture));
            row.Add(teachingWeeks <= 0 ? "—" : $"{absentPercent}%");
            row.Add(LevelText(absentPercent, settings));
            rows.Add(row);
        }

        var taNames = sessions
            .Select(s => s.TaName)
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Distinct()
            .ToList();

        // The printed sheet states the section's size the way the screen does: seated, capacity and
        // what is left. A department reads this on paper, where nothing can be hovered.
        var freeSeats = Math.Max(0, section.MaxCapacity - roster.Count);
        var title =
            $"كشف حضور القسم — {section.CourseTitle} ({section.CourseCode}) · سكشن {section.SectionNumber}"
            + $" · {roster.Count} مشغول من {section.MaxCapacity} · متاح {freeSeats} مقعد"
            + (taNames.Count > 0 ? $" · {string.Join("، ", taNames)}" : string.Empty)
            + $" | {sessions.Count} جلسة · {approvedCount} معتمدة · {teachingWeeks} أسبوع في الترم"
            + $" | خط الإنذار {settings.WarningAbsencePercent}% · خط الحرمان {settings.DenialAbsencePercent}%"
            + (approvedCount < sessions.Count
                ? " | * جلسة لم يُعتمد حضورها بعد — لا تدخل في النسبة"
                : string.Empty);

        // The summary belongs under the table, never in it: a totals row counted as a student
        // would make the sheet lie about how many students it lists.
        var footer =
            $"الإجمالي: {roster.Count} طالب · {sessions.Count} جلسة"
            + $" · إنذار {rows.Count(r => r[^1] == "إنذار")} · حرمان {rows.Count(r => r[^1] == "حرمان")}";

        var baseName =
            $"section-sheet-{section.CourseCode}-{section.SectionNumber}".Replace(' ', '-');

        return query.Format switch
        {
            ReportFormat.Excel => new FileDownloadResult(
                $"{baseName}.xlsx",
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                excel.CreateWorkbook(
                    "الكشف",
                    headers,
                    rows.Append(
                            (IReadOnlyList<string?>)
                                new[] { "الإجمالي" }
                                    .Concat(Enumerable.Repeat(string.Empty, headers.Count - 2))
                                    .Append(footer)
                                    .ToList()
                        )
                        .ToList()
                )
            ),
            _ => new FileDownloadResult(
                $"{baseName}.pdf",
                "application/pdf",
                pdf.CreateReport(
                    title,
                    PdfHeaders(headers),
                    rows.Select(r =>
                            (IReadOnlyList<string?>)
                                new[] { $"{r[0]} — {r[1]}" }.Concat(r.Skip(2)).ToList()
                        )
                        .ToList(),
                    footer,
                    Weights(sessions.Count)
                )
            ),
        };
    }

    /// <summary>
    /// On paper the name and the code share one cell. Eighteen equal columns on A4 squeezed both
    /// and split every code across two lines; a workbook keeps them separate, where a reader
    /// filters by code.
    /// </summary>
    private static IReadOnlyList<string> PdfHeaders(IReadOnlyList<string> headers)
    {
        var merged = new List<string> { "الطالب · الكود" };
        merged.AddRange(headers.Skip(2));
        return merged;
    }

    /// <summary>
    /// Column widths for the printed sheet: the name needs to stay on one line, the code needs
    /// its ten digits, and a tick needs almost nothing. Equal columns squeezed both and wrapped
    /// every name onto two lines.
    /// </summary>
    private static IReadOnlyList<float> Weights(int sessionCount)
    {
        // Past sixteen sessions the date is stacked over two short lines, so each column needs
        // far less width and the name keeps more of it.
        if (sessionCount > 16)
        {
            var wide = new List<float> { 3.4f };
            wide.AddRange(Enumerable.Repeat(0.85f, sessionCount));
            wide.AddRange([1.0f, 1.0f, 1.15f, 1.1f]);
            return wide;
        }

        var weights = new List<float> { 4.0f };
        // A dd/MM header is six characters; at 1.45 units it stays on one line, and the four
        // totals columns need room for their own words.
        weights.AddRange(Enumerable.Repeat(1.45f, sessionCount));
        weights.AddRange([1.15f, 1.15f, 1.3f, 1.25f]);
        return weights;
    }

    /// <summary>A cell has room for one glyph, so the sheet uses the letter each status starts with.</summary>
    private static string Symbol(AttendanceStatus? status) =>
        status switch
        {
            AttendanceStatus.Present => "✓",
            AttendanceStatus.Absent => "غ",
            AttendanceStatus.Late => "ت",
            AttendanceStatus.Excused => "ع",
            _ => string.Empty,
        };

    private static string LevelText(int absencePercent, AttendanceSettings settings) =>
        absencePercent >= settings.DenialAbsencePercent
            ? "حرمان"
            : absencePercent >= settings.WarningAbsencePercent
                ? "إنذار"
                : "—";
}
