using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Identity;
using Domain.Modules.Sections;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Sections.Enrollments;

public sealed class Enroll(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<Enroll.Command, Enroll.Response>
{
    public sealed record Command(Guid SectionId, IReadOnlyList<Guid> StudentIds)
        : IResultRequest<Response>,
            IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct) =>
            AcademicYearResolver.FromSectionAsync(db, SectionId, ct);
    }

    public sealed record Response(int EnrolledCount, int SkippedCount);

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.SectionId).NotEmpty();
            RuleFor(x => x.StudentIds).NotEmpty().WithMessage("يجب تحديد طالب واحد على الأقل.");
        }
    }

    public async Task<Result<Response>> Handle(Command command, CancellationToken ct = default)
    {
        var section = await context
            .Sections.Include(x => x.Staff)
            .SingleOrDefaultAsync(x => x.Id == command.SectionId, ct);

        if (section is null)
            return Section.Errors.NotFound(command.SectionId);

        if (!await context.Sections.CanTeachSectionAsync(context, userContext, section.Id, ct))
            return User.Errors.Forbidden();

        await using var transaction = await context.Database.BeginTransactionAsync(ct);

        // Serialize concurrent enrolments on the section row: this UPDATE holds an
        // exclusive lock until the transaction ends, so the count read below cannot
        // move under us. The handler-level check alone is a race between two requests.
        await context
            .Sections.Where(x => x.Id == section.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.UpdatedAt, DateTimeOffset.UtcNow), ct);

        var distinctIds = command.StudentIds.Distinct().ToList();
        var students = await context
            .Users.Include(x => x.UserRoles)
                .ThenInclude(x => x.Role)
            .Where(x => distinctIds.Contains(x.Id))
            .ToListAsync(ct);

        if (students.Count != distinctIds.Count)
            return User.Errors.NotFound(distinctIds.First(id => students.All(s => s.Id != id)));

        if (students.Any(x => !x.IsActive || x.UserType != UserType.Student))
            return SectionEnrollment.Errors.InvalidStudent();

        var alreadyInSection = await context
            .SectionEnrollments.Where(x => x.SectionId == section.Id)
            .Select(x => x.StudentId)
            .ToListAsync(ct);

        var newIds = distinctIds.Except(alreadyInSection).ToList();

        // One student, one section, per offering.
        var offeringSectionIds = await context
            .Sections.Where(x => x.CourseOfferingId == section.CourseOfferingId)
            .Select(x => x.Id)
            .ToListAsync(ct);

        var inOtherSection = await context
            .SectionEnrollments.Where(x =>
                offeringSectionIds.Contains(x.SectionId) && newIds.Contains(x.StudentId)
            )
            .Select(x => x.StudentId)
            .ToListAsync(ct);

        if (inOtherSection.Count != 0)
            return SectionEnrollment.Errors.AlreadyEnrolledInOffering();

        var enrolledCount = await context.SectionEnrollments.CountAsync(
            x => x.SectionId == section.Id,
            ct
        );
        if (enrolledCount + newIds.Count > section.MaxCapacity)
            return SectionEnrollment.Errors.SectionFull();

        foreach (var id in newIds)
            context.SectionEnrollments.Add(
                new SectionEnrollment { SectionId = section.Id, StudentId = id }
            );

        await context.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new Response(newIds.Count, distinctIds.Count - newIds.Count);
    }
}
