using Application.Authentication;
using Application.Common.Academic;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Curriculum;
using Domain.Modules.Identity;
using FluentValidation;

namespace Application.Features.SectionNotices;

public sealed class Update(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<Update.Command, BaseResponse>
{
    public sealed record Command(Guid Id, string Content)
        : IResultRequest<BaseResponse>,
            IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(
            IAppDbContext db,
            CancellationToken ct
        ) => AcademicYearResolver.FromNoticeAsync(db, Id, ct);
    }

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.Content).NotEmpty().MaximumLength(2000);
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var notice = await context.SectionNotices.GetByIdAsync(command.Id, ct);

        // الكاتب أو الأدمن فقط.
        if (notice.TA_Id != userContext.UserId && !userContext.IsAdmin)
            return User.Errors.Forbidden();

        notice.Content = command.Content.Trim();
        await context.SaveChangesAsync(ct);

        return new BaseResponse(notice.Id);
    }
}

