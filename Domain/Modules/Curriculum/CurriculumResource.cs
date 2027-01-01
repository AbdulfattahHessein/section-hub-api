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

        /// <summary>
        /// The same link twice in one week is never useful: a week shows the same file twice and
        /// the student cannot tell which row is the real one.
        /// </summary>
        public static Error DuplicateUrl(string url) =>
            new ValidationError(
                $"{nameof(CurriculumResource)}.{nameof(DuplicateUrl)}",
                $"الرابط ده موجود بالفعل في نفس الأسبوع: '{url}'."
            );

        public static Error DuplicateTitle(string title) =>
            new ValidationError(
                $"{nameof(CurriculumResource)}.{nameof(DuplicateTitle)}",
                $"يوجد مورد بنفس الاسم في الأسبوع ده: '{title}'."
            );
    }
}
