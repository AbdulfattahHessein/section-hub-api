using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using FluentValidation;

namespace Application.Features.AcademicYears;

public sealed class Unarchive(IAppDbContext context)
    : IResultRequestHandler<Unarchive.Command, BaseResponse>
{
    public sealed record Command(Guid Id) : IResultRequest<BaseResponse>;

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

        year.IsArchived = false;
        await context.SaveChangesAsync(ct);

        return new BaseResponse(year.Id);
    }
}
