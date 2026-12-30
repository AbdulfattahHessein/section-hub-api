using System.Globalization;
using Application.Common;
using Application.Common.CQRS;
using Application.Database;
using Application.Services.Reports;
using Domain.Common;
using Domain.Modules.Academic;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Attendance.Watch;

/// <summary>
/// The absence list as a file: the same rows the watch page shows, for a meeting or a
/// department file.
/// </summary>
/// <remarks>
/// The rows come from <see cref="GetFlaggedStudents"/> so the paper and the page cannot
/// disagree about who is on the list, and the scope rules stay in the one place that owns
/// them — an administrator's report covers the faculty, a TA's covers their own sections.
/// </remarks>
public sealed class ExportAbsenceReport(
    ISender sender,
    IAppDbContext context,
    IPdfService pdf,
    IExcelService excel
)
    : IResultRequestHandler<ExportAbsenceReport.Query, FileDownloadResult>
{
    public enum ReportFormat
    {
        Pdf = 1,
        Excel = 2,
        Csv = 3,
    }

    public sealed record Query(ReportFormat Format) : IResultRequest<FileDownloadResult>;

    public async Task<Result<FileDownloadResult>> Handle(
        Query query,
        CancellationToken ct = default
    )
    {
        var watch = await sender.Send(new GetFlaggedStudents.Query(), ct);
        if (watch.IsFailed)
            return watch.Error;

        var headers = new List<string>
        {
            "الطالب",
            "الكود",
            "المقرر",
            "السكشن",
            "جلسات معتمدة",
            "الغياب",
            "نسبة الغياب",
            "حضور الجلسات المنعقدة",
            "المستوى",
        };

        var rows = watch
            .Value.Students.Select(s =>
                (IReadOnlyList<string?>)
                    new[]
                    {
                        s.Name,
                        s.UniversityCode ?? string.Empty,
                        s.CourseCode,
                        s.SectionNumber,
                        s.Marked.ToString(CultureInfo.InvariantCulture),
                        s.TeachingWeeks > 0
                            ? $"{s.Absent.ToString(CultureInfo.InvariantCulture)} من {s.TeachingWeeks.ToString(CultureInfo.InvariantCulture)} أسبوع"
                            : s.Absent.ToString(CultureInfo.InvariantCulture),
                        $"{s.AbsencePercent.ToString(CultureInfo.InvariantCulture)}%",
                        // A fraction, not a bare percentage: 0% next to a 15% absence figure
                        // reads as "never showed up", which is a different claim.
                        $"{s.Attended.ToString(CultureInfo.InvariantCulture)} من {s.Marked.ToString(CultureInfo.InvariantCulture)} جلسة",
                        s.Level == "denial" ? "حرمان" : "إنذار",
                    }
            )
            .ToList();

        var denial = watch.Value.Students.Count(s => s.Level == "denial");
        var totals =
            $"الإجمالي: {watch.Value.Students.Count} طالب — إنذار {watch.Value.Students.Count - denial} · حرمان {denial}"
            + $" · خط الإنذار {watch.Value.WarningPercent.ToString(CultureInfo.InvariantCulture)}%"
            + $" · خط الحرمان {watch.Value.DenialPercent.ToString(CultureInfo.InvariantCulture)}%";

        // A printed list with only a date cannot be told apart from another term's copy, so the
        // title states the year and the term the rows came from — the same words the app uses.
        var termLabel = await TermLabelOfAsync(watch.Value.Students.Select(s => s.SectionId), ct);
        var title =
            "متابعة الغياب"
            + (termLabel.Length > 0 ? $" — {termLabel}" : string.Empty)
            + $" — {DisplayDate(DateTimeOffset.Now)}";

        // The workbook keeps the totals as its last row: a spreadsheet is read by summing
        // columns, and a row is what a reader can select and reuse.
        var excelRows = rows
            .Append(
                (IReadOnlyList<string?>)
                    new[] { "الإجمالي", string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, totals }
            )
            .ToList();

        return query.Format switch
        {
            ReportFormat.Csv => new FileDownloadResult(
                "absence-watch.csv",
                "text/csv; charset=utf-8",
                Csv(headers, rows)
            ),
            ReportFormat.Excel => new FileDownloadResult(
                "absence-watch.xlsx",
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                excel.CreateWorkbook("Absence", headers, excelRows)
            ),
            _ => new FileDownloadResult(
                "absence-watch.pdf",
                "application/pdf",
                pdf.CreateReport(title, headers, rows, totals)
            ),
        };
    }

    /// <summary>
    /// The same table as a CSV file, with the byte-order mark Excel needs to read Arabic, and
    /// the same formula-defusing quotes the browser-side export used.
    /// </summary>
    private static byte[] Csv(
        IReadOnlyList<string> headers,
        IReadOnlyList<IReadOnlyList<string?>> rows
    )
    {
        static string Cell(string? value)
        {
            var text = value ?? string.Empty;
            var safe = text.Length > 0 && "=+-@\t\r".Contains(text[0]) ? $"'{text}" : text;
            return $"\"{safe.Replace("\"", "\"\"")}\"";
        }

        var lines = rows
            .Prepend(headers.Cast<string?>().ToList())
            .Select(row => string.Join(",", row.Select(Cell)));

        return System.Text.Encoding.UTF8.GetBytes("\uFEFF" + string.Join("\r\n", lines));
    }

    private static string DisplayDate(DateTimeOffset value) =>
        value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    /// <summary>
    /// «2026/2027 — ترم اول» for the terms the listed sections sit in. One term is the normal
    /// case; a list that really spans terms names them all rather than picking one and lying.
    /// </summary>
    private async Task<string> TermLabelOfAsync(IEnumerable<Guid> sectionIds, CancellationToken ct)
    {
        var ids = sectionIds.Distinct().ToList();
        if (ids.Count == 0)
            return string.Empty;

        var terms = await context
            .Sections.AsNoTracking()
            .Where(s => ids.Contains(s.Id))
            .Select(s => new
            {
                Year = s.CourseOffering.Term.AcademicYear.Name,
                s.CourseOffering.Term.TermType,
            })
            .Distinct()
            .ToListAsync(ct);

        return string.Join(
            " · ",
            terms.Select(t => $"{t.Year} — {TermName(t.TermType)}").Distinct()
        );
    }

    private static string TermName(TermType type) =>
        type switch
        {
            TermType.Spring => "ترم ثاني",
            TermType.Summer => "ترم صيفي",
            _ => "ترم اول",
        };
}
