using Application.Services.Reports;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Infrastructure.Services.Reports;

public sealed class PdfService : IPdfService
{
    // Tahoma ships with Windows and carries full Arabic glyph coverage.
    private const string ArabicFont = "Tahoma";

    static PdfService()
    {
        QuestPDF.Settings.License = LicenseType.Community;

        // Since 2026.9.0 QuestPDF ignores OS-installed fonts unless this is enabled;
        // we target Windows, where Tahoma (full Arabic coverage) always exists.
        QuestPDF.Settings.UseSystemFonts = true;
    }

    public byte[] CreateReport(
        string title,
        IReadOnlyList<string> headers,
        IReadOnlyList<IReadOnlyList<string?>> rows,
        string? footer = null,
        IReadOnlyList<float>? columnWeights = null
    )
    {
        using var stream = new MemoryStream();

        Document
            .Create(container =>
                container.Page(page =>
                {
                    page.Size(PageSizes.A4.Landscape());
                    page.Margin(20);
                    page.ContentFromRightToLeft();
                    page.DefaultTextStyle(x => x.FontSize(9).FontFamily(ArabicFont));

                    page.Header()
                        .Column(col => col.Item().Text(title).FontSize(14).Bold());

                    page.Content()
                        .PaddingTop(10)
                        .Column(col =>
                        {
                            col.Item()
                                .Table(table =>
                                {
                                    table.ColumnsDefinition(columns =>
                                    {
                                        for (var i = 0; i < headers.Count; i++)
                                        {
                                            // A weight per column when the sheet asks for one;
                                            // equal shares otherwise.
                                            var weight =
                                                columnWeights is not null && i < columnWeights.Count
                                                    ? columnWeights[i]
                                                    : 1f;
                                            columns.RelativeColumn(weight);
                                        }
                                    });

                                    table.Header(header =>
                                    {
                                        foreach (var h in headers)
                                            header
                                                .Cell()
                                                .Background(Colors.Grey.Lighten2)
                                                .Border(0.5F)
                                                .BorderColor(Colors.Grey.Medium)
                                                .PaddingVertical(3)
                                                .PaddingHorizontal(4)
                                                .Text(h)
                                                .Bold();
                                    });

                                    foreach (var row in rows)
                                        for (var c = 0; c < headers.Count; c++)
                                            table
                                                .Cell()
                                                .Border(0.5F)
                                                .BorderColor(Colors.Grey.Lighten1)
                                                .PaddingVertical(3)
                                                .PaddingHorizontal(4)
                                                .Text(
                                                    row.Count > c && row[c] is { } value
                                                        ? value
                                                        : string.Empty
                                                );
                                });

                            if (!string.IsNullOrWhiteSpace(footer))
                                col.Item().PaddingTop(6).Text(footer).FontSize(9).Bold();
                        });

                    page.Footer()
                        .AlignRight()
                        .Text(t =>
                        {
                            // The document is Arabic; its page line should be too.
                            t.Span("صفحة ");
                            t.CurrentPageNumber();
                            t.Span(" من ");
                            t.TotalPages();
                        });
                })
            )
            .GeneratePdf(stream);

        return stream.ToArray();
    }
}
