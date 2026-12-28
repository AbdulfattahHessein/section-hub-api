namespace Application.Services.Reports;

public interface IPdfService
{
    /// <summary>
    /// One table under a title. <paramref name="footer"/> is printed as a line under the
    /// table (a totals line), never inside it: a summary is not a row of data.
    /// </summary>
    /// <param name="columnWeights">
    /// Relative width per column. A sheet with eighteen columns cannot give them all the same
    /// width: a name needs room to stay on one line and a tick does not. Omitted, the columns
    /// share the page equally.
    /// </param>
    byte[] CreateReport(
        string title,
        IReadOnlyList<string> headers,
        IReadOnlyList<IReadOnlyList<string?>> rows,
        string? footer = null,
        IReadOnlyList<float>? columnWeights = null
    );
}
