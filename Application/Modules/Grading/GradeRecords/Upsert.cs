using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Grading;
using Domain.Modules.Identity;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Grading.GradeRecords;

public sealed class Upsert(
    IAppDbContext context,
    IUserContext userContext,
    Application.Modules.Grading.GradeChanges.IGradeChangeWriter changeWriter
) : IResultRequestHandler<Upsert.Command>
{
    public sealed record Command(
        Guid AssessmentItemId,
        Guid StudentId,
        Guid? SessionId,
        decimal Score,
        string? Notes,
        string? Reason = null
    ) : IResultRequest, IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct) =>
            AcademicYearResolver.FromAssessmentItemAsync(db, AssessmentItemId, ct);
    }

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.AssessmentItemId).NotEmpty();
            RuleFor(x => x.StudentId).NotEmpty();
            RuleFor(x => x.Score)
                .GreaterThanOrEqualTo(0)
                .Must(s => s % 0.5m == 0)
                .WithMessage("الدرجة يجب أن تكون من مضاعفات 0.5 (مثال: 1، 1.5، 2).");
            RuleFor(x => x.Notes).MaximumLength(500);

            // A grade is a claim about a person's work; a change to it has to say why, or the
            // history answers "who" and "what" and never "why".
            RuleFor(x => x.Reason)
                .NotEmpty()
                .WithMessage("لازم تكتب سبب التعديل.")
                .MaximumLength(500);
        }
    }

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var item = await context.AssessmentItems.SingleOrDefaultAsync(
            x => x.Id == command.AssessmentItemId,
            ct
        );
        if (item is null)
            return AssessmentItem.Errors.NotFound(command.AssessmentItemId);

        if (command.Score > item.MaxScore)
            return StudentGradeRecord.Errors.ScoreOutOfRange(item.MaxScore);

        if (!await context.Users.AnyAsync(x => x.Id == command.StudentId, ct))
            return User.Errors.NotFound(command.StudentId);

        // A grade belongs to a student of the offering. The sheet only lists enrolled rows,
        // but the endpoint is reachable on its own, and an orphan grade would count into
        // nobody's totals while still appearing in the item's records.
        if (
            !await context.SectionEnrollments.AnyAsync(
                x =>
                    x.StudentId == command.StudentId
                    && x.Section.CourseOfferingId == item.CourseOfferingId,
                ct
            )
        )
            return StudentGradeRecord.Errors.StudentNotEnrolled();

        Guid? sessionId = null;
        if (command.SessionId.HasValue)
        {
            var session = await context.ActualSectionSessions.AccessibleSessionAsync(
                userContext,
                command.SessionId.Value,
                ct
            );
            if (session is null)
                return User.Errors.Forbidden();
            sessionId = session.Id;
        }
        // Without a session: teaching/lead within the offering — one EXISTS instead of 3 roundtrips.
        else if (
            !await context.Sections.CanAccessOfferingAsync(
                context,
                userContext,
                item.CourseOfferingId,
                ct
            )
        )
            return User.Errors.Forbidden();

        var record = await context.StudentGradeRecords.SingleOrDefaultAsync(
            x => x.AssessmentItemId == item.Id && x.StudentId == command.StudentId,
            ct
        );

        if (record is null)
        {
            record = new StudentGradeRecord
            {
                AssessmentItemId = item.Id,
                StudentId = command.StudentId,
                RecordedBy_TA_Id = userContext.UserId,
            };
            context.StudentGradeRecords.Add(record);
        }

        record.ActualSectionSessionId = sessionId;
        record.Score = command.Score;
        record.Notes = string.IsNullOrWhiteSpace(command.Notes) ? null : command.Notes.Trim();
        record.RecordedBy_TA_Id = userContext.UserId;

        await context.SaveChangesAsync(ct);

        await changeWriter.AttachReasonAsync(record.Id, command.Reason ?? string.Empty, ct);

        return Result.Success();
    }
}
