namespace Application.Services.Reports;

public interface IPdfService
{
    byte[] CreateReport(
        string title,
        IReadOnlyList<string> headers,
        IReadOnlyList<IReadOnlyList<string?>> rows
    );
}
