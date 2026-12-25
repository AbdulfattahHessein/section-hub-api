namespace Application.Services.Reports;

public interface IPdfService
{
    /// <summary>
    /// One table under a title. <paramref name="footer"/> is printed as a line under the
    /// table (a totals line), never inside it: a summary is not a row of data.
    /// </summary>
    byte[] CreateReport(
        string title,
        IReadOnlyList<string> headers,
        IReadOnlyList<IReadOnlyList<string?>> rows,
        string? footer = null
    );
}
