using Microsoft.EntityFrameworkCore;

namespace Application.Common.Pagination;

public interface IPagedList
{
    Pagination Pagination { get; }
}

public class PagedList<T>(List<T> items, int totalCount, int currentPage, int pageSize) : IPagedList
{
    public List<T> Items { get; set; } = items;
    public Pagination Pagination { get; } = new(totalCount, currentPage, pageSize);
}

public static class PagedListExtensions
{
    public static async Task<PagedList<T>> ToPagedListAsync<T>(
        this IQueryable<T> source,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default
    )
    {
        // Normalize untrusted input before it reaches the database query.
        pageNumber = Math.Max(Pagination.MIN_PAGE_NUMBER, pageNumber);
        pageSize = Math.Clamp(pageSize, Pagination.MIN_PAGE_SIZE, Pagination.MAX_PAGE_SIZE);

        var totalCount = await source.CountAsync(ct);

        var items = await source.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        return new PagedList<T>(items, totalCount, pageNumber, pageSize);
    }
}
