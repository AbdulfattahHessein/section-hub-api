using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Modules.Swaps.Common;
using Domain.Common;
using Domain.Modules.Sections;
using Domain.Modules.Swaps;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Swaps.Requests;

/// <summary>
/// A student asks to leave the section they are enrolled in for another one of the
/// same offering. The current section is not taken from the client: it has to be
/// the real enrolment, so a stale screen cannot create a request that moves nobody.
/// </summary>
public sealed class Create(IAppDbContext context, IUserContext userContext, SwapSettings settings)
    : IResultRequestHandler<Create.Command, BaseResponse>
{
    public sealed record Command(Guid FromSectionId, Guid ToSectionId)
        : IResultRequest<BaseResponse>,
            IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct) =>
            AcademicYearResolver.FromSectionAsync(db, FromSectionId, ct);
    }

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.FromSectionId).NotEmpty();
            RuleFor(x => x.ToSectionId).NotEmpty();
        }
    }

    public async Task<Result<BaseResponse>> Handle(
        Command command,
        CancellationToken ct = default
    )
    {
        var me = userContext.UserId;

        if (command.FromSectionId == command.ToSectionId)
            return SwapRequest.Errors.SameSection();

        var from = await context
            .Sections.Include(x => x.CourseOffering)
            .SingleOrDefaultAsync(x => x.Id == command.FromSectionId, ct);
        if (from is null)
            return Section.Errors.NotFound(command.FromSectionId);

        // The request is anchored to a real enrolment, not to a section the client names.
        if (
            !await context.SectionEnrollments.AnyAsync(
                e => e.SectionId == from.Id && e.StudentId == me,
                ct
            )
        )
            return SwapRequest.Errors.NotEnrolled();

        var to = await context.Sections.SingleOrDefaultAsync(x => x.Id == command.ToSectionId, ct);
        if (to is null)
            return Section.Errors.NotFound(command.ToSectionId);

        if (to.CourseOfferingId != from.CourseOfferingId)
            return SwapRequest.Errors.DifferentOffering();

        if (
            await context.SwapRequests.AnyAsync(
                r =>
                    r.StudentId == me
                    && r.CourseOfferingId == from.CourseOfferingId
                    && (r.Status == SwapRequestStatus.Pending
                        || r.Status == SwapRequestStatus.InProposal),
                ct
            )
        )
            return SwapRequest.Errors.AlreadyActive();

        var request = new SwapRequest
        {
            StudentId = me,
            CourseOfferingId = from.CourseOfferingId,
            FromSectionId = from.Id,
            ToSectionId = to.Id,
            Status = SwapRequestStatus.Pending,
            ExpiresAt = DateTimeOffset.UtcNow.AddDays(settings.RequestLifetimeDays),
        };

        context.SwapRequests.Add(request);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(request.Id);
    }
}
