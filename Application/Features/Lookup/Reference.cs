using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Academic;
using Domain.Modules.Venues;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Lookup;

public sealed class Venues(IAppDbContext context)
    : IResultRequestHandler<Venues.Query, List<Venues.Option>>
{
    public sealed record Query : IResultRequest<List<Option>>;

    public sealed record Option(Guid Id, string Name, VenueType VenueType, int Capacity);

    public async Task<Result<List<Option>>> Handle(Query query, CancellationToken ct = default) =>
        await context
            .Venues.OrderBy(x => x.Name)
            .Select(x => new Option(x.Id, x.Name, x.VenueType, x.Capacity))
            .ToListAsync(ct);
}

public sealed class Terms(IAppDbContext context)
    : IResultRequestHandler<Terms.Query, List<Terms.Option>>
{
    public sealed record Query : IResultRequest<List<Option>>;

    public sealed record Option(Guid Id, Guid AcademicYearId, string AcademicYearName, TermType TermType, bool IsCurrent);

    public async Task<Result<List<Option>>> Handle(Query query, CancellationToken ct = default) =>
        await context
            .Terms.OrderBy(x => x.StartDate)
            .Select(x => new Option(x.Id, x.AcademicYearId, x.AcademicYear.Name, x.TermType, x.IsCurrent))
            .ToListAsync(ct);
}

public sealed class Courses(IAppDbContext context)
    : IResultRequestHandler<Courses.Query, List<Courses.Option>>
{
    public sealed record Query : IResultRequest<List<Option>>;

    public sealed record Option(Guid Id, string Code, string Title);

    public async Task<Result<List<Option>>> Handle(Query query, CancellationToken ct = default) =>
        await context
            .Courses.OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code, x.Title))
            .ToListAsync(ct);
}

public sealed class Years(IAppDbContext context)
    : IResultRequestHandler<Years.Query, List<Years.Option>>
{
    public sealed record Query : IResultRequest<List<Option>>;

    public sealed record Option(Guid Id, string Name, bool IsActive);

    public async Task<Result<List<Option>>> Handle(Query query, CancellationToken ct = default) =>
        await context
            .AcademicYears.OrderByDescending(x => x.StartDate)
            .Select(x => new Option(x.Id, x.Name, x.IsActive))
            .ToListAsync(ct);
}

public sealed class Weeks(IAppDbContext context)
    : IResultRequestHandler<Weeks.Query, List<Weeks.Option>>
{
    public sealed record Query(Guid? CourseOfferingId) : IResultRequest<List<Option>>;

    public sealed record Option(Guid Id, Guid CourseOfferingId, int WeekNumber, string Title);

    public async Task<Result<List<Option>>> Handle(Query query, CancellationToken ct = default)
    {
        var q = context.CurriculumWeeks.AsQueryable();
        if (query.CourseOfferingId.HasValue)
            q = q.Where(x => x.CourseOfferingId == query.CourseOfferingId.Value);

        return await q
            .OrderBy(x => x.WeekNumber)
            .Select(x => new Option(x.Id, x.CourseOfferingId, x.WeekNumber, x.Title))
            .ToListAsync(ct);
    }
}
