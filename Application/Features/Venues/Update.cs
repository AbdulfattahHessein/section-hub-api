using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Venues;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Venues;

public sealed class Update(IAppDbContext context)
    : IResultRequestHandler<Update.Command, BaseResponse>
{
    public sealed record Command(
        Guid Id,
        string Name,
        VenueType VenueType,
        string? Building,
        string? Floor,
        int Capacity,
        Create.LabDetailsDto? LabDetails
    ) : IResultRequest<BaseResponse>;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.Name).NotEmpty().MaximumLength(128);
            RuleFor(x => x.VenueType).IsInEnum();
            RuleFor(x => x.Building).MaximumLength(128);
            RuleFor(x => x.Floor).MaximumLength(32);
            RuleFor(x => x.Capacity).GreaterThan(0);
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var venue = await context.Venues.GetByIdAsync(command.Id, ct);

        var name = command.Name.Trim();
        if (name != venue.Name && await context.Venues.AnyAsync(x => x.Name == name, ct))
            return Venue.Errors.DuplicateName(name);

        venue.Name = name;
        venue.VenueType = command.VenueType;
        venue.Building = command.Building?.Trim();
        venue.Floor = command.Floor?.Trim();
        venue.Capacity = command.Capacity;
        venue.LabDetails = command.LabDetails is null
            ? null
            : new LabDetails
            {
                ComputersCount = command.LabDetails.ComputersCount,
                HasProjector = command.LabDetails.HasProjector,
                HasInternet = command.LabDetails.HasInternet,
                Notes = command.LabDetails.Notes?.Trim(),
            };

        await context.SaveChangesAsync(ct);

        return new BaseResponse(venue.Id);
    }
}
