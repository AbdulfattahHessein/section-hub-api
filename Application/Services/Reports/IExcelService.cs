namespace Application.Services.Reports;

public interface IExcelService
{
    byte[] CreateWorkbook(
        string sheetName,
        IReadOnlyList<string> headers,
        IReadOnlyList<IReadOnlyList<string?>> rows
    );

    /// <summary>
    /// Reads all rows (including the header row at index 0) from the first
    /// worksheet. Cells are trimmed strings; blank cells become empty strings.
    /// Row index + 1 equals the Excel row number.
    /// </summary>
    IReadOnlyList<IReadOnlyList<string>> ReadRows(byte[] content);
}
