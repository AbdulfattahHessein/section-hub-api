using Domain.Common;

namespace Domain.Modules.Identity;

public sealed partial class Permission : Entity
{
    public required string Name { get; set; }
    public required string DisplayName { get; set; }
    public required string Resource { get; set; }
    public required string Action { get; set; }

    public ICollection<RolePermission> RolePermissions { get; set; } = [];
}

public sealed partial class Permission
{
    public static class Permissions
    {
        public static class Users
        {
            public const string Create = "users:create";
            public const string View = "users:view";
            public const string Update = "users:update";
            public const string Delete = "users:delete";
        }

        public static class Roles
        {
            public const string Create = "roles:create";
            public const string View = "roles:view";
            public const string Update = "roles:update";
            public const string Delete = "roles:delete";
        }

        public static class PermissionsResource
        {
            public const string View = "permissions:view";
            public const string Update = "permissions:update";
        }

        public static class Notifications
        {
            public const string View = "notifications:view";
            public const string Update = "notifications:update";
        }

        public static class AcademicYears
        {
            public const string Create = "academic-years:create";
            public const string View = "academic-years:view";
            public const string Update = "academic-years:update";
            public const string Delete = "academic-years:delete";
        }

        public static class Terms
        {
            public const string Create = "terms:create";
            public const string View = "terms:view";
            public const string Update = "terms:update";
            public const string Delete = "terms:delete";
        }

        public static class Courses
        {
            public const string Create = "courses:create";
            public const string View = "courses:view";
            public const string Update = "courses:update";
            public const string Delete = "courses:delete";
        }

        public static class Offerings
        {
            public const string Create = "offerings:create";
            public const string View = "offerings:view";
            public const string Update = "offerings:update";
            public const string UpdateScore = "offerings:update-score";
            public const string Delete = "offerings:delete";
        }

        public static class Venues
        {
            public const string Create = "venues:create";
            public const string View = "venues:view";
            public const string Update = "venues:update";
            public const string Delete = "venues:delete";
        }

        public static class Sections
        {
            public const string Create = "sections:create";
            public const string View = "sections:view";
            public const string Update = "sections:update";
            public const string Delete = "sections:delete";
        }

        public static class ScheduleSlots
        {
            public const string Create = "schedule-slots:create";
            public const string View = "schedule-slots:view";
            public const string Update = "schedule-slots:update";
            public const string Delete = "schedule-slots:delete";
        }

        public static class Sessions
        {
            public const string Create = "sessions:create";
            public const string View = "sessions:view";
            public const string Update = "sessions:update";
            public const string Delete = "sessions:delete";
        }

        public static class CalendarExceptions
        {
            public const string Create = "calendar-exceptions:create";
            public const string View = "calendar-exceptions:view";
            public const string Update = "calendar-exceptions:update";
            public const string Delete = "calendar-exceptions:delete";
        }

        public static class CurriculumWeeks
        {
            public const string Create = "curriculum-weeks:create";
            public const string View = "curriculum-weeks:view";
            public const string Update = "curriculum-weeks:update";
            public const string Delete = "curriculum-weeks:delete";
        }

        public static class CurriculumResources
        {
            public const string Create = "curriculum-resources:create";
            public const string View = "curriculum-resources:view";
            public const string Update = "curriculum-resources:update";
            public const string Delete = "curriculum-resources:delete";
        }

        public static class SectionNotices
        {
            public const string Create = "section-notices:create";
            public const string View = "section-notices:view";
            public const string Update = "section-notices:update";
            public const string Delete = "section-notices:delete";
        }

        public static class Enrollments
        {
            public const string Create = "enrollments:create";
            public const string View = "enrollments:view";
            public const string Update = "enrollments:update";
            public const string Delete = "enrollments:delete";
        }

        public static class Attendance
        {
            public const string Create = "attendance:create";
            public const string View = "attendance:view";
            public const string Update = "attendance:update";
            public const string Delete = "attendance:delete";
        }

        public static class AssessmentItems
        {
            public const string Create = "assessment-items:create";
            public const string View = "assessment-items:view";
            public const string Update = "assessment-items:update";
            public const string Delete = "assessment-items:delete";
        }

        public static class GradeRecords
        {
            public const string Create = "grade-records:create";
            public const string View = "grade-records:view";
            public const string Update = "grade-records:update";
            public const string Delete = "grade-records:delete";
        }

        public static class Bonus
        {
            public const string Create = "bonus:create";
            public const string View = "bonus:view";
            public const string Update = "bonus:update";
            public const string Delete = "bonus:delete";
        }

        public static class StudentProfiles
        {
            public const string View = "student-profiles:view";
        }
    }

    public static class Errors
    {
        public static Error NotFound(Guid id) =>
            new NotFoundError(
                $"{nameof(Permission)}.{nameof(NotFound)}",
                $"تعذر العثور على الصلاحية ذات المعرف '{id}'."
            );

        public static Error NotFoundByName(string name) =>
            new NotFoundError(
                $"{nameof(Permission)}.{nameof(NotFoundByName)}",
                $"تعذر العثور على الصلاحية '{name}'."
            );
    }
}
