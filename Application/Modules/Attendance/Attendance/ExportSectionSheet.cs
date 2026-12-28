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
                CourseTitle = s.CourseOffering.Course.Title,
                CourseCode = s.CourseOffering.Course.Code,
            })
            .SingleOrDefaultAsync(ct);

        if (section is null)
            return Domain.Modules.Identity.User.Errors.Forbidden();

        // The same rule as every other section-scoped read: an admin sees every section, a TA
        // only the ones they teach.
        var scope = context.TeachingSectionIds(userContext);
        if (
            !userContext.IsAdmin
            && (scope is null || !await scope.AnyAsync(id => id == query.SectionId, ct))
        )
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

        // The session columns carry the week number and the date, so a printed sheet can be
        // matched to the timetable without the screen in front of you.
        var headers = new List<string> { "الطالب", "الكود" };
        headers.AddRange(
            sessions.Select(s =>
                $"أ{s.WeekNumber} · {s.Date.ToString("dd/MM", CultureInfo.InvariantCulture)}"
            )
        );
        headers.AddRange(["حضر", "غاب", "نسبة الغياب", "الحالة"]);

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
                if (status is AttendanceStatus.Present or AttendanceStatus.Late)
                    present++;
                if (status is AttendanceStatus.Absent)
                    absent++;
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

        var title =
            $"كشف حضور القسم — {section.CourseTitle} ({section.CourseCode}) · سكشن {section.SectionNumber}"
            + (taNames.Count > 0 ? $" · {string.Join("، ", taNames)}" : string.Empty)
            + $" | {sessions.Count} جلسة · {teachingWeeks} أسبوع في الترم"
            + $" | خط التحذير {settings.WarningAbsencePercent}% · خط المنع {settings.DenialAbsencePercent}%";

        // The summary belongs under the table, never in it: a totals row counted as a student
        // would make the sheet lie about how many students it lists.
        var footer =
            $"الإجمالي: {roster.Count} طالب · {sessions.Count} جلسة"
            + $" · تحذير {rows.Count(r => r[^1] == "تحذير")} · منع {rows.Count(r => r[^1] == "منع")}";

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
                pdf.CreateReport(title, headers, rows, footer)
            ),
        };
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
            ? "منع"
            : absencePercent >= settings.WarningAbsencePercent
                ? "تحذير"
                : "—";
}
