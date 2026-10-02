using Domain.Common;

namespace Domain.Modules.Academic;

public sealed partial class AcademicYear : Entity
{
    public required string Name { get; set; }
    public DateTimeOffset StartDate { get; set; }
    public DateTimeOffset EndDate { get; set; }
    public bool IsActive { get; set; }
    public bool IsArchived { get; set; }

    public ICollection<Term> Terms { get; set; } = [];
}

public sealed partial class AcademicYear
{
    public static class Errors
    {
        public static Error NotFound(Guid id) =>
            new NotFoundError(
                $"{nameof(AcademicYear)}.{nameof(NotFound)}",
                $"تعذر العثور على السنة الأكاديمية ذات المعرف '{id}'."
            );

        public static Error DuplicateName(string name) =>
            new ValidationError(
                $"{nameof(AcademicYear)}.DuplicateName",
                $"يوجد سنة أكاديمية مسجلة بالفعل بالاسم '{name}'."
            );

        public static Error AlreadyArchived() =>
            new ValidationError(
                $"{nameof(AcademicYear)}.AlreadyArchived",
                "لا يمكن التعديل على سنة أكاديمية مؤرشفة."
            );
    }
}
