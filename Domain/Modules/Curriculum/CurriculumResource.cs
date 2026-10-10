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

public sealed partial class CurriculumResource : Entity
{
    public Guid CurriculumWeekId { get; set; }
    public required string Title { get; set; }
    public ResourceType ResourceType { get; set; }
    public required string Url { get; set; }
    public bool IsPublic { get; set; } = true;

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
