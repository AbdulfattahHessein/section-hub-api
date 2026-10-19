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

namespace Application.Modules.Curriculum.SectionNotices;

public sealed class Create(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<Create.Command, Create.Response>
{
    public sealed record Command(
        Guid CurriculumWeekId,
        IReadOnlyList<Guid> SectionIds,
        string Content
    ) : IResultRequest<Response>, IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct) =>
            AcademicYearResolver.FromCurriculumWeekAsync(db, CurriculumWeekId, ct);
    }

    public sealed record Response(int CreatedCount);

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.CurriculumWeekId).NotEmpty();
            RuleFor(x => x.SectionIds).NotEmpty().WithMessage("يجب تحديد سكشن واحد على الأقل.");
            RuleFor(x => x.Content).NotEmpty().MaximumLength(2000);
        }
    }

    public async Task<Result<Response>> Handle(Command command, CancellationToken ct = default)
    {
        var week = await context.CurriculumWeeks.SingleOrDefaultAsync(
            x => x.Id == command.CurriculumWeekId,
            ct
        );
        if (week is null)
            return CurriculumWeek.Errors.NotFound(command.CurriculumWeekId);

        var sectionIds = command.SectionIds.Distinct().ToList();
        var sections = await context.Sections.Where(x => sectionIds.Contains(x.Id)).ToListAsync(ct);

        if (sections.Count != sectionIds.Count)
        {
            var found = sections.Select(x => x.Id).ToHashSet();
            return Section.Errors.NotFound(sectionIds.First(id => !found.Contains(id)));
        }

        if (sections.Any(x => x.CourseOfferingId != week.CourseOfferingId))
            return new ValidationError(
                "SectionNotice.WeekMismatch",
                "الأسبوع الأكاديمي لا ينتمي لنفس طرح مقرر السكشن."
            );

        // Publishing into sections where I am primary — except admin and the offering lead. No role names.
        if (!userContext.IsAdmin)
        {
            var leadId = await context
                .CourseOfferings.Where(o => o.Id == week.CourseOfferingId)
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
                    CurriculumWeekId = week.Id,
                    TA_Id = userContext.UserId,
                    Content = content,
                }
            );
        }

        await context.SaveChangesAsync(ct);

        return new Response(sections.Count);
    }
}
