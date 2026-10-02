using Domain.Modules.Academic;
using Domain.Modules.Attendance;
using Domain.Modules.Curriculum;
using Domain.Modules.Grading;
using Domain.Modules.Identity;
using Domain.Modules.Sections;
using Domain.Modules.Venues;
using Domain.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Application.Database;

public interface IAppDbContext : IDisposable
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    DbSet<TEntity> Set<TEntity>()
        where TEntity : class;
    DbSet<Notification> Notifications { get; }
    DbSet<User> Users { get; }
    DbSet<Role> Roles { get; }
    DbSet<Permission> Permissions { get; }
    DbSet<UserRole> UserRoles { get; }
    DbSet<RolePermission> RolePermissions { get; }
    DbSet<AcademicYear> AcademicYears { get; }
    DbSet<Term> Terms { get; }
    DbSet<Course> Courses { get; }
    DbSet<CourseOffering> CourseOfferings { get; }
    DbSet<Venue> Venues { get; }
    DbSet<Section> Sections { get; }
    DbSet<SectionStaff> SectionStaff { get; }
    DbSet<SectionScheduleSlot> SectionScheduleSlots { get; }
    DbSet<ActualSectionSession> ActualSectionSessions { get; }
    DbSet<AcademicCalendarException> AcademicCalendarExceptions { get; }
    DbSet<CurriculumWeek> CurriculumWeeks { get; }
    DbSet<CurriculumResource> CurriculumResources { get; }
    DbSet<SectionNotice> SectionNotices { get; }
    DbSet<SectionEnrollment> SectionEnrollments { get; }
    DbSet<AttendanceRecord> AttendanceRecords { get; }
    DbSet<AssessmentItem> AssessmentItems { get; }
    DbSet<StudentGradeRecord> StudentGradeRecords { get; }
    DbSet<StudentBonusRecord> StudentBonusRecords { get; }

    public DatabaseFacade Database { get; }
}
