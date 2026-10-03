using Application.Authentication;
using Application.Common.Authorization;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Grading;
using Domain.Modules.Identity;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.GradeRecords;

public sealed class Upsert(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<Upsert.Command, BaseResponse>
{
    public sealed record Command(
        Guid AssessmentItemId,
        Guid StudentId,
        Guid? SessionId,
        decimal Score,
        string? Notes
    ) : IResultRequest<BaseResponse>;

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
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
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

        Guid? sessionId = null;
        if (command.SessionId.HasValue)
        {
            var session = await SectionAccess.GetAccessibleSessionAsync(
                context,
                userContext,
                command.SessionId.Value,
                ct
            );
            if (session is null)
                return User.Errors.Forbidden();
            sessionId = session.Id;
        }
        else
        {
            // بدون جلسة: يجب أن يكون المنفذ مشرفا على الطرح (أدمن/أستاذ) أو معيدا في أحد سكاشنه.
            if (!SectionAccess.IsAdmin(userContext))
            {
                var offeringSections = await context
                    .Sections.Where(x => x.CourseOfferingId == item.CourseOfferingId)
                    .Select(x => x.Id)
                    .ToListAsync(ct);

                var isLead = await context.CourseOfferings.AnyAsync(
                    x => x.Id == item.CourseOfferingId && x.LeadInstructorId == userContext.UserId,
                    ct
                );
                var isStaff = await context.SectionStaff.AnyAsync(
                    x => offeringSections.Contains(x.SectionId) && x.TA_UserId == userContext.UserId,
                    ct
                );
                if (!isLead && !isStaff)
                    return User.Errors.Forbidden();
            }
        }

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

        return new BaseResponse(record.Id);
    }
}
