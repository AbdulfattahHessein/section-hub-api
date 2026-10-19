using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Curriculum;
using Domain.Modules.Identity;
using Domain.Modules.Sections;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Sections.SectionNotices;

public sealed class Create(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<Create.Command, Create.Response>
{
    public sealed record Command(
        IReadOnlyList<Guid> SectionIds,
        string Content,
        Guid? CurriculumWeekId = null
    ) : IResultRequest<Response>, IGuardArchivedYear
    {
        public async Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct)
        {
            // Anchored on the week when there is one, otherwise on the first section.
            if (CurriculumWeekId is { } weekId)
                return await AcademicYearResolver.FromCurriculumWeekAsync(db, weekId, ct);

            var sectionId = SectionIds.FirstOrDefault();
            return sectionId == Guid.Empty
                ? null
                : await AcademicYearResolver.FromSectionAsync(db, sectionId, ct);
        }
    }

    public sealed record Response(int CreatedCount);

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.SectionIds).NotEmpty().WithMessage("يجب تحديد سكشن واحد على الأقل.");
            RuleFor(x => x.Content).NotEmpty().MaximumLength(2000);
        }
    }

    public async Task<Result<Response>> Handle(Command command, CancellationToken ct = default)
    {
        var sectionIds = command.SectionIds.Distinct().ToList();
        var sections = await context.Sections.Where(x => sectionIds.Contains(x.Id)).ToListAsync(ct);

        if (sections.Count != sectionIds.Count)
        {
            var found = sections.Select(x => x.Id).ToHashSet();
            return Section.Errors.NotFound(sectionIds.First(id => !found.Contains(id)));
        }

        // One offering per notice — every section in the batch must teach the same course.
        var offeringId = sections.Select(x => x.CourseOfferingId).FirstOrDefault();
        if (offeringId == Guid.Empty || sections.Any(x => x.CourseOfferingId != offeringId))
            return SectionNotice.Errors.MixedOfferings();

        // The optional week must belong to that same offering.
        if (command.CurriculumWeekId is { } weekId)
        {
            var weekOfferingId = await context
                .CurriculumWeeks.Where(x => x.Id == weekId)
                .Select(x => (Guid?)x.CourseOfferingId)
                .SingleOrDefaultAsync(ct);

            if (weekOfferingId is null)
                return CurriculumWeek.Errors.NotFound(weekId);

            if (weekOfferingId.Value != offeringId)
                return SectionNotice.Errors.WeekMismatch();
        }

        // Publishing into sections where I am primary — except admin and the offering lead. No role names.
        if (!userContext.IsAdmin)
        {
            var leadId = await context
                .CourseOfferings.Where(o => o.Id == offeringId)
                .Select(o => o.LeadInstructorId)
                .SingleAsync(ct);

            if (leadId != userContext.UserId)
            {
                var primaryCount = await context.SectionStaff.CountAsync(
                    x =>
                        sectionIds.Contains(x.SectionId)
                        && x.TA_UserId == userContext.UserId
                        && x.IsPrimary,
                    ct
                );
                if (primaryCount != sectionIds.Count)
                    return User.Errors.Forbidden();
            }
        }

        var content = command.Content.Trim();
        foreach (var section in sections)
        {
            context.SectionNotices.Add(
                new SectionNotice
                {
                    SectionId = section.Id,
                    CurriculumWeekId = command.CurriculumWeekId,
                    TA_Id = userContext.UserId,
                    Content = content,
                }
            );
        }

        await context.SaveChangesAsync(ct);

        return new Response(sections.Count);
    }
}
