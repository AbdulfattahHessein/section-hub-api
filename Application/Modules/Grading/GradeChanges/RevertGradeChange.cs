using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Grading;
using Domain.Modules.Identity;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Grading.GradeChanges;

/// <summary>
/// Puts a grade back to the value it had before its last change. The old value is written as a
/// new change carrying its own reason — nothing is deleted and nothing is rewritten, so the
/// history still shows the change and the correction that followed it.
/// </summary>
public sealed class RevertGradeChange(
    IAppDbContext context,
    IUserContext userContext,
    IGradeChangeWriter changeWriter
) : IResultRequestHandler<RevertGradeChange.Command, RevertGradeChange.Response>
{
    public sealed record Command(Guid GradeRecordId, string Reason)
        : IResultRequest<Response>;

    public sealed record Response(decimal Score);

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.GradeRecordId).NotEmpty();
            RuleFor(x => x.Reason).NotEmpty().WithMessage("لازم تكتب سبب الرجوع.").MaximumLength(500);
        }
    }

    public async Task<Result<Response>> Handle(Command command, CancellationToken ct = default)
    {
        var record = await context
            .StudentGradeRecords.Include(r => r.AssessmentItem)
            .SingleOrDefaultAsync(r => r.Id == command.GradeRecordId, ct);

        if (record is null)
            return StudentGradeRecord.Errors.NotFound(command.GradeRecordId);

        // Writing a grade needs the same right the sheet needs, and the same course scope.
        var allowed = await context.Sections.CanAccessOfferingAsync(
            context,
            userContext,
            record.AssessmentItem.CourseOfferingId,
            ct
        );
        if (!allowed)
            return User.Errors.Forbidden();

        var previous = await changeWriter.PreviousScoreAsync(record.Id, ct);
        if (previous is null)
            return StudentGradeRecord.Errors.NothingToRevert();

        record.Score = previous.Value;
        record.RecordedBy_TA_Id = userContext.UserId;

        await context.SaveChangesAsync(ct);
        await changeWriter.AttachReasonAsync(record.Id, command.Reason, ct);

        return Result<Response>.Success(new Response(previous.Value));
    }
}
