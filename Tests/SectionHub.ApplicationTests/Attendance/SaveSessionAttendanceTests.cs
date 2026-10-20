using Application.Modules.Attendance.Attendance;
using Domain.Modules.Attendance;
using Xunit;

namespace SectionHub.ApplicationTests.Attendance;

/// <summary>
/// A batch is the whole sheet in one save, so the rules that used to be enforced per student
/// have to hold for the list: one row per student, and an excuse never arrives bare.
/// </summary>
public sealed class SaveSessionAttendanceTests
{
    private static SaveSessionAttendance.Command Sheet(
        params SaveSessionAttendance.MarkItem[] marks
    ) => new(Guid.NewGuid(), [.. marks]);

    private static SaveSessionAttendance.MarkItem Mark(
        AttendanceStatus status,
        string? reason = null,
        Guid? studentId = null
    ) => new(studentId ?? Guid.NewGuid(), status, reason);

    [Fact]
    public void A_sheet_that_marks_the_same_student_twice_is_rejected()
    {
        var studentId = Guid.NewGuid();
        var command = Sheet(
            Mark(AttendanceStatus.Present, studentId: studentId),
            Mark(AttendanceStatus.Absent, studentId: studentId)
        );

        var result = new SaveSessionAttendance.Validator().Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.ErrorMessage.Contains("نفس الطالب"));
    }

    [Fact]
    public void An_excused_mark_needs_a_reason()
    {
        var result = new SaveSessionAttendance.Validator()
            .Validate(Sheet(Mark(AttendanceStatus.Excused)));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.ErrorMessage.Contains("سبب العذر"));
    }

    [Fact]
    public void A_sheet_of_distinct_marks_is_valid()
    {
        var command = Sheet(
            Mark(AttendanceStatus.Present),
            Mark(AttendanceStatus.Absent),
            Mark(AttendanceStatus.Excused, reason: "مرضي")
        );

        Assert.True(new SaveSessionAttendance.Validator().Validate(command).IsValid);
    }
}
