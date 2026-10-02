using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using FluentValidation;

namespace Application.Features.AcademicYears;

public sealed class Archive(IAppDbContext context)
    : IResultRequestHandler<Archive.Command, BaseResponse>
{
    public sealed record Command(Guid Id, bool IsArchived) : IResultRequest<BaseResponse>;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty();
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var year = await context.AcademicYears.GetByIdAsync(command.Id, ct);

        if (command.IsArchived && year.IsActive)
            return new ValidationError(
                "AcademicYear.ActiveCannotArchive",
                "لا يمكن أرشفة السنة النشطة. فعل سنة أخرى أولا."
            );

        year.IsArchived = command.IsArchived;
        await context.SaveChangesAsync(ct);

        return new BaseResponse(year.Id);
    }
}
