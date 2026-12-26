using Domain.Modules.Academic;
using Domain.Modules.Attendance;
using Domain.Modules.Curriculum;
using Domain.Modules.Grading;
using Domain.Modules.Identity;
using Domain.Modules.Notifications;
using Domain.Modules.Sections;
using Domain.Modules.Swaps;
using Domain.Modules.Venues;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Application.Database;

public interface IAppDbContext : IDisposable
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    DbSet<TEntity> Set<TEntity>()
        where TEntity : class;
    DbSet<Notification> Notifications { get; }
    DbSet<UserNotificationSettings> UserNotificationSettings { get; }
    DbSet<User> Users { get; }
    DbSet<Role> Roles { get; }
    DbSet<Permission> Permissions { get; }
    DbSet<UserRole> UserRoles { get; }
    DbSet<RolePermission> RolePermissions { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<AcademicYear> AcademicYears { get; }
    DbSet<Term> Terms { get; }
    DbSet<TermWeek> TermWeeks { get; }
    DbSet<Course> Courses { get; }
    DbSet<CourseOffering> CourseOfferings { get; }
    DbSet<Venue> Venues { get; }
    DbSet<Section> Sections { get; }
    DbSet<SectionStaff> SectionStaff { get; }
    DbSet<SectionScheduleSlot> SectionScheduleSlots { get; }
    DbSet<ActualSectionSession> ActualSectionSessions { get; }
    DbSet<CurriculumWeek> CurriculumWeeks { get; }
    DbSet<CurriculumResource> CurriculumResources { get; }
    DbSet<SectionNotice> SectionNotices { get; }
    DbSet<SectionEnrollment> SectionEnrollments { get; }
    DbSet<AttendanceRecord> AttendanceRecords { get; }
    DbSet<AttendanceCheckInCode> AttendanceCheckInCodes { get; }
    DbSet<AttendanceSetting> AttendanceSettings { get; }
    DbSet<AssessmentItem> AssessmentItems { get; }
    DbSet<StudentGradeRecord> StudentGradeRecords { get; }
    DbSet<StudentBonusRecord> StudentBonusRecords { get; }
    DbSet<SwapRequest> SwapRequests { get; }
    DbSet<SwapProposal> SwapProposals { get; }
    DbSet<SwapProposalParticipant> SwapProposalParticipants { get; }

    public DatabaseFacade Database { get; }

    /// <summary>
    /// What the current unit of work has staged but not saved. Callers that own a unit of work
    /// larger than one handler — the outbox pump — need this to undo a part that failed.
    /// </summary>
    public ChangeTracker ChangeTracker { get; }
}
