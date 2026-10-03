using Application.Database;
using Domain.Modules.Venues;
using Microsoft.EntityFrameworkCore;

namespace Database.Seeders;

/// <summary>
/// Demo venues for local testing. Idempotent: existing names are skipped.
/// </summary>
internal static class VenuesSeedData
{
    private static readonly Venue[] Defaults =
    [
        new()
        {
            Name = "معمل حاسب 1",
            VenueType = VenueType.Lab,
            Building = "مبنى الحاسبات",
            Floor = "الأول",
            Capacity = 30,
            LabDetails = new LabDetails
            {
                ComputersCount = 25,
                HasProjector = true,
                HasInternet = true,
                Notes = "أجهزة Windows + Visual Studio",
            },
        },
        new()
        {
            Name = "معمل حاسب 2",
            VenueType = VenueType.Lab,
            Building = "مبنى الحاسبات",
            Floor = "الأول",
            Capacity = 30,
            LabDetails = new LabDetails
            {
                ComputersCount = 20,
                HasProjector = true,
                HasInternet = true,
                Notes = null,
            },
        },
        new()
        {
            Name = "مدرج د",
            VenueType = VenueType.LectureHall,
            Building = "المبنى الرئيسي",
            Floor = "الأرضي",
            Capacity = 200,
            LabDetails = null,
        },
        new()
        {
            Name = "قاعة 101",
            VenueType = VenueType.Classroom,
            Building = "مبنى المحاضرات",
            Floor = "الأول",
            Capacity = 50,
            LabDetails = null,
        },
    ];

    public static async Task SeedAsync(
        IAppDbContext context,
        CancellationToken cancellationToken = default
    )
    {
        var existing = await context.Venues.Select(x => x.Name).ToListAsync(cancellationToken);

        var missing = Defaults.Where(x => !existing.Contains(x.Name)).ToList();
        if (missing.Count == 0)
            return;

        await context.Venues.AddRangeAsync(missing, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
    }
}
