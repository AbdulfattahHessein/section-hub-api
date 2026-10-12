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
        var sheet = workbook.Worksheets.FirstOrDefault();
        if (sheet is null)
            return [];

        var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 0;
        var lastColumn = sheet.LastColumnUsed()?.ColumnNumber() ?? 0;

        var rows = new List<IReadOnlyList<string>>(lastRow);
        for (var r = 1; r <= lastRow; r++)
        {
            var cells = new List<string>(lastColumn);
            for (var c = 1; c <= lastColumn; c++)
                cells.Add(sheet.Cell(r, c).GetValue<string>()?.Trim() ?? string.Empty);
            rows.Add(cells);
        }

        return rows;
    }
}
