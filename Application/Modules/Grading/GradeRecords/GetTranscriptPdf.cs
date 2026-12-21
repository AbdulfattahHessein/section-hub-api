using System.Globalization;
using Application.Common;
using Application.Common.CQRS;
using Application.Services.Reports;
using Domain.Common;
using MediatR;

namespace Application.Modules.Grading.GradeRecords;

/// <summary>
/// The transcript as a printable PDF. It reuses <see cref="GetTranscript"/> for both the data
/// and its access rules instead of copying them: a second reader of the same numbers is a
/// second place for them to disagree.
/// </summary>
public sealed class GetTranscriptPdf(ISender sender, IPdfService pdf)
    : IResultRequestHandler<GetTranscriptPdf.Query, FileDownloadResult>
{
    public sealed record Query(Guid CourseOfferingId, Guid StudentId)
        : IResultRequest<FileDownloadResult>;

    public async Task<Result<FileDownloadResult>> Handle(
        Query query,
        CancellationToken ct = default
    )
    {
        var transcript = await sender.Send(
            new GetTranscript.Query(query.CourseOfferingId, query.StudentId),
            ct
        );
        if (transcript.IsFailed)
            return transcript.Error;

        var t = transcript.Value;
        var headers = new List<string> { "البند", "العظمى", "الدرجة", "ملاحظات" };
        var rows = t
            .Grades.Select(g =>
                (IReadOnlyList<string?>)
                    new[]
                    {
                        g.Title,
                        g.MaxScore.ToString(CultureInfo.InvariantCulture),
                        g.Score?.ToString(CultureInfo.InvariantCulture) ?? "—",
                        g.Notes ?? string.Empty,
                    }
            )
            .ToList();

        rows.Add(
            [
                "إجمالي الدرجات",
                string.Empty,
                t.GradesTotal.ToString(CultureInfo.InvariantCulture),
                string.Empty,
            ]
        );
        rows.Add(
            [
                "البونص",
                string.Empty,
                t.BonusTotal.ToString(CultureInfo.InvariantCulture),
                $"{t.Bonuses.Count} سجل",
            ]
        );
        rows.Add(
            [
                "الإجمالي الخام",
                string.Empty,
                t.RawTotal.ToString(CultureInfo.InvariantCulture),
                string.Empty,
            ]
        );
        rows.Add(
            [
                $"المعتمد (سقف {t.YearWorkMaxScore.ToString(CultureInfo.InvariantCulture)})",
                string.Empty,
                t.CappedTotal.ToString(CultureInfo.InvariantCulture),
                t.IsCapped ? "تم تطبيق سقف الدرجة" : string.Empty,
            ]
        );

        var content = pdf.CreateReport("كشف درجات الطالب", headers, rows);

        return new FileDownloadResult($"transcript-{t.StudentId}.pdf", "application/pdf", content);
    }
}
