using System.Globalization;
using Application.Services.Reports;
using ClosedXML.Excel;

namespace Infrastructure.Services.Reports;

public sealed class ExcelService : IExcelService
{
    public byte[] CreateWorkbook(
        string sheetName,
        IReadOnlyList<string> headers,
        IReadOnlyList<IReadOnlyList<string?>> rows
    )
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(sheetName);

        for (var c = 0; c < headers.Count; c++)
        {
            var cell = sheet.Cell(1, c + 1);
            cell.Value = headers[c];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.LightGray;
        }

        for (var r = 0; r < rows.Count; r++)
        for (var c = 0; c < headers.Count; c++)
            sheet.Cell(r + 2, c + 1).Value = rows[r][c] ?? string.Empty;

        sheet.Columns(1, headers.Count).AdjustToContents(1, Math.Max(2, rows.Count + 1), 60);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    public IReadOnlyList<IReadOnlyList<string>> ReadRows(byte[] content)
    {
        using var stream = new MemoryStream(content);
        using var workbook = new XLWorkbook(stream);

        // Real spreadsheets often carry an empty default sheet plus the data
        // sheet. Prefer the first visible sheet that actually holds data;
        // fall back to the first visible one, then the first at all.
        var sheet =
            workbook.Worksheets.FirstOrDefault(w =>
                w.Visibility == XLWorksheetVisibility.Visible && w.LastRowUsed() is not null
            )
            ?? workbook.Worksheets.FirstOrDefault(w =>
                w.Visibility == XLWorksheetVisibility.Visible
            )
            ?? workbook.Worksheets.FirstOrDefault();

        if (sheet is null)
            return [];

        var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 0;
        if (lastRow == 0)
            return [];

        var lastColumn = sheet.LastColumnUsed()?.ColumnNumber() ?? 0;

        var rows = new List<IReadOnlyList<string>>(lastRow);
        for (var r = 1; r <= lastRow; r++)
        {
            var cells = new List<string>(lastColumn);
            for (var c = 1; c <= lastColumn; c++)
                cells.Add(Render(sheet.Cell(r, c)));
            rows.Add(cells);
        }

        return rows;
    }

    /// <summary>
    /// Turns any cell into trimmed display text. Numeric codes must never leak
    /// scientific notation ("1E+15") or culture noise; dates render in a fixed
    /// invariant format; errors and formulas degrade to their text form.
    /// </summary>
    private static string Render(IXLCell cell)
    {
        var value = cell.Value;

        switch (cell.DataType)
        {
            case XLDataType.Number:
                var number = value.GetNumber();
                // Whole numbers (university codes, counts) print raw — doubles
                // beyond 1e15 would otherwise come back as scientific notation.
                return number == Math.Truncate(number) && Math.Abs(number) < 1e15
                    ? number.ToString("0", CultureInfo.InvariantCulture)
                    : number.ToString(CultureInfo.InvariantCulture);

            case XLDataType.DateTime:
                return value
                    .GetDateTime()
                    .ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

            case XLDataType.TimeSpan:
                return value.GetTimeSpan().ToString(@"hh\:mm\:ss");

            case XLDataType.Boolean:
                return value.GetBoolean() ? "true" : "false";

            case XLDataType.Error:
                return string.Empty;

            case XLDataType.Text:
                return value.GetText().Trim();

            case XLDataType.Blank:
            default:
                return string.Empty;
        }
    }
}
