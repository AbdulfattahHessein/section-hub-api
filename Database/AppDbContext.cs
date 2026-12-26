using Application.Database;
using Database.Auditing;
using Database.Extensions;
using Database.Outbox;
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

namespace Database;

internal sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : DbContext(options),
        IAppDbContext
{
    public DbSet<Notification> Notifications { get; set; }
    public DbSet<UserNotificationSettings> UserNotificationSettings { get; set; }
    public DbSet<OutboxMessage> OutboxMessages { get; set; }
    public DbSet<User> Users { get; set; }
    public DbSet<Role> Roles { get; set; }
    public DbSet<Permission> Permissions { get; set; }
    public DbSet<UserRole> UserRoles { get; set; }
    public DbSet<RolePermission> RolePermissions { get; set; }
    public DbSet<RefreshToken> RefreshTokens { get; set; }
    public DbSet<AuditLog> AuditLogs { get; set; }
    public DbSet<AcademicYear> AcademicYears { get; set; }
    public DbSet<Term> Terms { get; set; }
    public DbSet<TermWeek> TermWeeks { get; set; }
    public DbSet<Course> Courses { get; set; }
    public DbSet<CourseOffering> CourseOfferings { get; set; }
    public DbSet<Venue> Venues { get; set; }
    public DbSet<Section> Sections { get; set; }
    public DbSet<SectionStaff> SectionStaff { get; set; }
    public DbSet<SectionScheduleSlot> SectionScheduleSlots { get; set; }
    public DbSet<ActualSectionSession> ActualSectionSessions { get; set; }
    public DbSet<CurriculumWeek> CurriculumWeeks { get; set; }
    public DbSet<CurriculumResource> CurriculumResources { get; set; }
    public DbSet<SectionNotice> SectionNotices { get; set; }
    public DbSet<SectionEnrollment> SectionEnrollments { get; set; }
    public DbSet<AttendanceRecord> AttendanceRecords { get; set; }
    public DbSet<AttendanceCheckInCode> AttendanceCheckInCodes { get; set; }
    public DbSet<AttendanceSetting> AttendanceSettings { get; set; }
    public DbSet<AssessmentItem> AssessmentItems { get; set; }
    public DbSet<StudentGradeRecord> StudentGradeRecords { get; set; }
    public DbSet<StudentBonusRecord> StudentBonusRecords { get; set; }
    public DbSet<SwapRequest> SwapRequests { get; set; }
    public DbSet<SwapProposal> SwapProposals { get; set; }
    public DbSet<SwapProposalParticipant> SwapProposalParticipants { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        modelBuilder.ApplyNewSequentialIdConfiguration();
    }
}
