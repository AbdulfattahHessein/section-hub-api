namespace Application.Services.Reports;

public interface IExcelService
{
    byte[] CreateWorkbook(
        string sheetName,
        IReadOnlyList<string> headers,
        IReadOnlyList<IReadOnlyList<string?>> rows
    );
}
