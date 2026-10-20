using Domain.Modules.Attendance;
using Domain.Modules.Sections;

namespace Application.Common.Attendance;

/// <summary>
/// The rows that make up a student's own attendance. One definition shared by every reader
/// (warning, dashboards, profile) so the same record never counts in one screen and not in
/// another: a guest row belongs to another section's roster, and a cancelled session never
/// happened.
/// </summary>
public static class AttendanceQueries
{
    public static IQueryable<AttendanceRecord> Countable(
        this IQueryable<AttendanceRecord> records
    ) =>
        records.Where(r => !r.IsGuest && r.Session.Status != SessionStatus.Cancelled);
}
