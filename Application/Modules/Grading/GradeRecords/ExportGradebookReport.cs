using System.Globalization;
using Application.Common;
using Application.Common.CQRS;
using Application.Database;
using Application.Services.Reports;
using Domain.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Grading.GradeRecords;

/// <summary>
/// The gradebook as a sheet a TA prints or hands in: one row per student, one column per
/// assessment item, then the bonus and the totals the screen shows.
/// </summary>
/// <remarks>
/// The rows come from <see cref="GetGradebook"/>, so the paper cannot disagree with the
/// screen, and the access rules (who may open this offering, and how much of it) stay in
/// that one handler.
/// </remarks>
public sealed class ExportGradebookReport(
    ISender sender,
    IAppDbContext context,
    IPdfService pdf,
    IExcelService excel
) : IResultRequestHandler<ExportGradebookReport.Query, FileDownloadResult>
{
    public enum ReportFormat
    {
        Pdf = 1,
        Excel = 2,
    }

    public sealed record Query(Guid CourseOfferingId, Guid? SectionId, ReportFormat Format)
        : IResultRequest<FileDownloadResult>;

    public async Task<Result<FileDownloadResult>> Handle(
        Query query,
        CancellationToken ct = default
    )
    {
        var sheet = await sender.Send(
            new GetGradebook.Query(query.CourseOfferingId, query.SectionId),
            ct
        );
        if (sheet.IsFailed)
            return sheet.Error;

        var offering = await context
            .CourseOfferings.AsNoTracking()
            .Where(x => x.Id == query.CourseOfferingId)
            .Select(x => new
            {
                CourseCode = x.Course.Code,
                CourseName = x.Course.Title,
            })
            .SingleOrDefaultAsync(ct);

        if (offering is null)
            return Domain.Modules.Identity.User.Errors.Forbidden();

        var sectionNumber = query.SectionId is null
            ? "كل السكاشن"
            : await context
                .Sections.AsNoTracking()
                .Where(s => s.Id == query.SectionId)
                .Select(s => s.SectionNumber)
                .SingleOrDefaultAsync(ct) ?? "—";

        var headers = new List<string> { "الطالب", "الكود" };
        headers.AddRange(sheet.Value.Items.Select(i => $"{i.Title} ({Number(i.MaxScore)})"));
        headers.Add("إضافي");
        headers.Add("المجموع");
        headers.Add($"الدرجة من {Number(sheet.Value.YearWorkMaxScore)}");

        var rows = sheet
            .Value.Rows.Select(r =>
                (IReadOnlyList<string?>)
                    sheet
                        .Value.Items.Select(i =>
                            r.Scores.TryGetValue(i.Id, out var score) && score is not null
                                ? Number(score.Value)
                                : string.Empty
                        )
                        .Prepend(r.UniversityCode ?? string.Empty)
                        .Prepend(r.Name)
                        .Append(Number(r.BonusTotal))
                        .Append(Number(r.RawTotal))
                        .Append(Number(r.CappedTotal))
                        .ToList()
            )
            .ToList();

        var capped = sheet.Value.Rows.Sum(r => r.CappedTotal);
        var average = sheet.Value.Rows.Count == 0 ? 0 : capped / sheet.Value.Rows.Count;
        var totals =
            $"الإجمالي: {sheet.Value.Rows.Count} طالب · متوسط أعمال السنة {Number(average)} من {Number(sheet.Value.YearWorkMaxScore)}";

        var title = $"شيت الدرجات — {offering.CourseCode} {sectionNumber} · {offering.CourseName}";

        var excelRows = rows
            .Append(
                (IReadOnlyList<string?>)
                    headers
                        .Select(h => h == "الطالب" ? "الإجمالي" : string.Empty)
                        .ToArray()
                        .Select((v, i) => i == headers.Count - 1 ? totals : v)
                        .ToList()
            )
            .ToList();

        var baseName = $"gradebook-{offering.CourseCode}-{sectionNumber}".Replace(' ', '-');

        return query.Format switch
        {
            ReportFormat.Excel => new FileDownloadResult(
                $"{baseName}.xlsx",
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                excel.CreateWorkbook("Gradebook", headers, excelRows)
            ),
            _ => new FileDownloadResult(
                $"{baseName}.pdf",
                "application/pdf",
                pdf.CreateReport(title, headers, rows, totals)
            ),
        };
    }

    private static string Number(decimal value) =>
        value.ToString("0.##", CultureInfo.InvariantCulture);
}
