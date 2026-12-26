using System.Globalization;
using Application.Common;
using Application.Common.CQRS;
using Application.Services.Reports;
using Domain.Common;
using MediatR;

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
public sealed class ExportAbsenceReport(ISender sender, IPdfService pdf, IExcelService excel)
    : IResultRequestHandler<ExportAbsenceReport.Query, FileDownloadResult>
{
    public enum ReportFormat
    {
        Pdf = 1,
        Excel = 2,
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
            "محسوب",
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
                        $"{s.Rate.ToString(CultureInfo.InvariantCulture)}%",
                        s.Level == "denial" ? "منع" : "تحذير",
                    }
            )
            .ToList();

        var denial = watch.Value.Students.Count(s => s.Level == "denial");
        var totals =
            $"الإجمالي: {watch.Value.Students.Count} طالب — تحذير {watch.Value.Students.Count - denial} · منع {denial}"
            + $" · خط التحذير {watch.Value.WarningPercent.ToString(CultureInfo.InvariantCulture)}%"
            + $" · خط المنع {watch.Value.DenialPercent.ToString(CultureInfo.InvariantCulture)}%";

        var title = $"متابعة الغياب — {ArabicDate(DateTimeOffset.Now)}";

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

    private static string ArabicDate(DateTimeOffset value) =>
        ToArabicDigits(value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture));

    private static string ToArabicDigits(string value)
    {
        Span<char> buffer = stackalloc char[value.Length];

        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            buffer[i] = c is >= '0' and <= '9' ? (char)('\u0660' + (c - '0')) : c;
        }

        return new string(buffer);
    }
}
