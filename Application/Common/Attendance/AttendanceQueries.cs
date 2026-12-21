using Domain.Modules.Attendance;
using Domain.Modules.Sections;

namespace Application.Common.Attendance;

/// <summary>
/// The rows that make up a student's attendance. One definition shared by every reader
/// (warning, dashboards, profile) so the same record never counts in one screen and not in
/// another: a cancelled session never happened, and a student has at most one countable row
/// per course week (enforced when marking), including a week they attended as a guest.
/// </summary>
public static class AttendanceQueries
{
    public static IQueryable<AttendanceRecord> Countable(
        this IQueryable<AttendanceRecord> records
    ) => records.Where(r => r.Session.Status != SessionStatus.Cancelled);
}
