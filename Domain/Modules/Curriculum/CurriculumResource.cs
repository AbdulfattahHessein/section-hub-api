using Domain.Common;

namespace Domain.Modules.Curriculum;

public enum ResourceType
{
    Pdf = 1,
    Slides = 2,
    Video = 3,
    Link = 4,
    Other = 5,
}

public enum TargetAudience
{
    All = 1,
    InstructorsOnly = 2,
}

public sealed partial class CurriculumResource : Entity
{
    public Guid CurriculumWeekId { get; set; }
    public required string Title { get; set; }
    public ResourceType ResourceType { get; set; }
    public required string Url { get; set; }
    public TargetAudience TargetAudience { get; set; }

    public CurriculumWeek CurriculumWeek { get; set; } = null!;
}

public sealed partial class CurriculumResource
{
    public static class Errors
    {
        public static Error NotFound(Guid id) =>
            new NotFoundError(
                $"{nameof(CurriculumResource)}.{nameof(NotFound)}",
                $"تعذر العثور على المورد التعليمي ذي المعرف '{id}'."
            );
    }
}
