using Domain.Common;
using Domain.Modules.Venues;

namespace Domain.Modules.Sections;

public sealed partial class SectionScheduleSlot : Entity
{
    public Guid SectionId { get; set; }
    public Guid VenueId { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }

    public Section Section { get; set; } = null!;
    public Venue Venue { get; set; } = null!;
}

public sealed partial class SectionScheduleSlot
{
    public static class Errors
    {
        public static Error NotFound(Guid id) =>
            new NotFoundError(
                $"{nameof(SectionScheduleSlot)}.{nameof(NotFound)}",
                $"تعذر العثور على الميعاد المخطط ذي المعرف '{id}'."
            );

        public static Error InvalidTimeRange() =>
            new ValidationError(
                $"{nameof(SectionScheduleSlot)}.InvalidTimeRange",
                "وقت النهاية يجب أن يكون بعد وقت البداية."
            );

        public static Error VenueConflict() =>
            new ValidationError(
                $"{nameof(SectionScheduleSlot)}.VenueConflict",
                "القاعة محجوزة في هذا اليوم والوقت لسكشن آخر."
            );
    }
}
