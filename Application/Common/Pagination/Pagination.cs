namespace Application.Common.Pagination;

public record Pagination
{
    public const int MAX_PAGE_SIZE = 1000;
    public const int MIN_PAGE_NUMBER = 1;
    public const int MIN_PAGE_SIZE = 1;

    public Pagination(int totalCount, int pageNumber = 1, int pageSize = 10)
    {
        TotalCount = totalCount;

        PageSize = Math.Min(Math.Max(pageSize, MIN_PAGE_SIZE), MAX_PAGE_SIZE);

        TotalPages = (int)Math.Ceiling((double)TotalCount / PageSize);

        PageNumber = Math.Max(MIN_PAGE_NUMBER, Math.Min(TotalPages, pageNumber));

        HasPreviousPage = PageNumber > 1 && TotalPages > 1;

        HasNextPage = PageNumber < TotalPages;
    }

    public int TotalCount { get; }
    public int PageNumber { get; }
    public int PageSize { get; }
    public int TotalPages { get; }
    public bool HasPreviousPage { get; }
    public bool HasNextPage { get; }
}
