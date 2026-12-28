using Application.Common.Academic;
using Application.Modules.Attendance.Attendance;
using Xunit;

namespace SectionHub.ApplicationTests.Attendance;

/// <summary>
/// The warning is read by two different people, and the demo cannot show both: a live mark is the
/// only way a notice is born, so the sentence itself is asserted here from fixed inputs. The
/// inputs are the case the dashboard shows — two absences in a thirteen-week term, section S3 —
/// and the denial case, the first absence that reaches 25%.
///
/// The digits are Latin on every page (the owner's decision, 28 Dec 2026), so a notice carrying an
/// Arabic-Indic digit is a bug the tests can catch.
/// </summary>
public sealed class AttendanceNotificationTextTests
{
    private const string Student = "أحمد محمود";
    private const string Course = "CS101";
    private const string Section = "S3";
    private const int TeachingWeeks = 13;

    [Fact]
    public void The_student_is_told_their_own_rate_in_the_second_person()
    {
        var percent = TermWeeks.AbsencePercent(2, TeachingWeeks, 2);

        Assert.Equal(15, percent);
        Assert.Equal(
            "بلغت نسبة غيابك في CS101 — سكشن S3: 2 غياب من 13 أسبوع = 15٪ من الترم.",
            AttendanceNotificationText.Student(Course, Section, 2, TeachingWeeks, percent, isDenial: false)
        );
        Assert.Equal("تنبيه غياب", AttendanceNotificationText.StudentTitle(isDenial: false));
    }

    [Fact]
    public void The_ta_is_told_about_the_student_in_the_third_person_by_name()
    {
        var percent = TermWeeks.AbsencePercent(2, TeachingWeeks, 2);

        Assert.Equal(
            "بلغت نسبة غياب أحمد محمود في CS101 — سكشن S3 15٪ من الترم: 2 غياب من 13 أسبوع. راجع كشف الحضور.",
            AttendanceNotificationText.Staff(Student, Course, Section, 2, TeachingWeeks, percent, isDenial: false)
        );
        Assert.Equal("إنذار غياب طالب", AttendanceNotificationText.StaffTitle(isDenial: false));
    }

    [Fact]
    public void The_student_is_told_the_denial_line_was_crossed_and_what_to_do()
    {
        var percent = TermWeeks.AbsencePercent(4, TeachingWeeks, 4);

        Assert.Equal(31, percent);
        Assert.Equal(
            "بلغت نسبة غيابك في CS101 — سكشن S3: 4 غياب من 13 أسبوع = 31٪ من الترم."
                + " وصلت لنطاق الحرمان — تواصل مع معيد السكشن فوراً.",
            AttendanceNotificationText.Student(Course, Section, 4, TeachingWeeks, percent, isDenial: true)
        );
        Assert.Equal("إنذار حرمان", AttendanceNotificationText.StudentTitle(isDenial: true));
    }

    [Fact]
    public void The_ta_is_told_the_student_reached_the_denial_line()
    {
        var percent = TermWeeks.AbsencePercent(4, TeachingWeeks, 4);

        Assert.Equal(
            "وصل أحمد محمود إلى نطاق الحرمان في CS101 — سكشن S3: 4 غياب من 13 أسبوع = 31٪ من الترم."
                + " راجع كشف الحضور.",
            AttendanceNotificationText.Staff(Student, Course, Section, 4, TeachingWeeks, percent, isDenial: true)
        );
        Assert.Equal("إنذار حرمان طالب", AttendanceNotificationText.StaffTitle(isDenial: true));
    }

    [Theory]
    [InlineData(2, 15, false)]
    [InlineData(4, 31, true)]
    public void No_reader_is_ever_given_a_session_denominator_or_an_arabic_indic_digit(
        int absent,
        int percent,
        bool isDenial
    )
    {
        var texts = new[]
        {
            AttendanceNotificationText.Student(Course, Section, absent, TeachingWeeks, percent, isDenial),
            AttendanceNotificationText.Staff(Student, Course, Section, absent, TeachingWeeks, percent, isDenial),
        };

        foreach (var text in texts)
        {
            Assert.DoesNotContain("جلسة", text);
            Assert.Contains("من 13 أسبوع", text);
            // Latin digits only: an Arabic-Indic digit next to a Latin one reads as another number.
            Assert.DoesNotContain(text, c => c is >= '\u0660' and <= '\u0669');
        }
    }
}
