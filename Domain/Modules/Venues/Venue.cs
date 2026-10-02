using Domain.Common;

namespace Domain.Modules.Venues;

public enum VenueType
{
    Lab = 1,
    LectureHall = 2,
    Classroom = 3,
}

public sealed class LabDetails
{
    public int? ComputersCount { get; set; }
    public bool HasProjector { get; set; }
    public bool HasInternet { get; set; }
    public string? Notes { get; set; }
}

public sealed partial class Venue : Entity
{
    public required string Name { get; set; }
    public VenueType VenueType { get; set; }
    public string? Building { get; set; }
    public string? Floor { get; set; }
    public int Capacity { get; set; }
    public LabDetails? LabDetails { get; set; }
}

public sealed partial class Venue
{
    public static class Errors
    {
        public static Error NotFound(Guid id) =>
            new NotFoundError(
                $"{nameof(Venue)}.{nameof(NotFound)}",
                $"تعذر العثور على المكان ذي المعرف '{id}'."
            );

        public static Error DuplicateName(string name) =>
            new ValidationError(
                $"{nameof(Venue)}.DuplicateName",
                $"يوجد مكان مسجل بالفعل بالاسم '{name}'."
            );
    }
}
