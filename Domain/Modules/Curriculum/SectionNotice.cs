using Domain.Common;
using Domain.Modules.Identity;
using Domain.Modules.Sections;

namespace Domain.Modules.Curriculum;

public sealed partial class SectionNotice : Entity
{
    public Guid SectionId { get; set; }
    public Guid CurriculumWeekId { get; set; }
    public Guid TA_Id { get; set; }
    public required string Content { get; set; }

    public Section Section { get; set; } = null!;
    public CurriculumWeek CurriculumWeek { get; set; } = null!;
    public User TA { get; set; } = null!;
}

public sealed partial class SectionNotice
{
    public static class Errors
    {
        public static Error NotFound(Guid id) =>
            new NotFoundError(
                $"{nameof(SectionNotice)}.{nameof(NotFound)}",
                $"تعذر العثور على الإعلان ذي المعرف '{id}'."
            );
    }
}
