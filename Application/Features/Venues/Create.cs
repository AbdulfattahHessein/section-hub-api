using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Venues;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Venues;

public sealed class Create(IAppDbContext context)
    : IResultRequestHandler<Create.Command, BaseResponse>
{
    public sealed record LabDetailsDto(
        int? ComputersCount,
        bool HasProjector,
        bool HasInternet,
        string? Notes
    );

    public sealed record Command(
        string Name,
        VenueType VenueType,
        string? Building,
        string? Floor,
        int Capacity,
        LabDetailsDto? LabDetails
    ) : IResultRequest<BaseResponse>;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Name).NotEmpty().MaximumLength(128);
            RuleFor(x => x.VenueType).IsInEnum();
            RuleFor(x => x.Building).MaximumLength(128);
            RuleFor(x => x.Floor).MaximumLength(32);
            RuleFor(x => x.Capacity).GreaterThan(0);
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var name = command.Name.Trim();

        if (await context.Venues.AnyAsync(x => x.Name == name, ct))
            return Venue.Errors.DuplicateName(name);

        var venue = new Venue
        {
            Name = name,
            VenueType = command.VenueType,
            Building = command.Building?.Trim(),
            Floor = command.Floor?.Trim(),
            Capacity = command.Capacity,
            LabDetails = command.LabDetails is null
                ? null
                : new LabDetails
                {
                    ComputersCount = command.LabDetails.ComputersCount,
                    HasProjector = command.LabDetails.HasProjector,
                    HasInternet = command.LabDetails.HasInternet,
                    Notes = command.LabDetails.Notes?.Trim(),
                },
        };

        context.Venues.Add(venue);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(venue.Id);
    }
}
