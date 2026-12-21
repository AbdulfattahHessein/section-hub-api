using System.Linq.Expressions;
using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Identity;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Sections.Enrollments;

public sealed class GetRoster(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetRoster.Query, List<GetRoster.Response>>
{
    public sealed record Query(Guid SectionId) : IResultRequest<List<Response>>;

    public sealed record Response
    {
        public required Guid StudentId { get; init; }
        public required string Name { get; init; }
        public required string Email { get; init; }
        public string? UniversityCode { get; init; }
    };

    public static Expression<Func<SectionEnrollment, Response>> Selector =>
        e => new Response
        {
            StudentId = e.StudentId,
            Name = e.Student.Name,
            Email = e.Student.Email,
            UniversityCode = e.Student.UniversityCode,
        };

    public async Task<Result<List<Response>>> Handle(Query query, CancellationToken ct = default)
    {
        if (!await context.Sections.AnyAsync(x => x.Id == query.SectionId, ct))
            return Section.Errors.NotFound(query.SectionId);

        if (!await context.Sections.CanTeachSectionAsync(context, userContext, query.SectionId, ct))
            return User.Errors.Forbidden();

        return await context
            .SectionEnrollments.Where(x => x.SectionId == query.SectionId)
            .OrderBy(x => x.Student.Name)
            .Select(Selector)
            .ToListAsync(ct);
    }
}
