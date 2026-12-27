using Application.Modules.Attendance.Attendance;
using Xunit;

namespace SectionHub.ApplicationTests.Attendance;

/// <summary>
/// The notices already in people's feeds were written against the wrong denominator. Rewriting
/// them is a correction of a sent message, so the rule is: keep the notice, use the student's own
/// record, and withdraw a claim the corrected figure no longer supports — in the text, where the
/// reader sees it.
/// </summary>
public sealed class AttendanceNoticeRewriteTests
{
    private const int Denial = 25;

    [Fact]
    public void A_ta_notice_about_one_absence_loses_its_denial_claim_and_says_why()
    {
        var result = AttendanceNoticeRewrite.Rewrite(
            new OldNotice("مريم أحمد", "S3", Absent: 1, TeachingWeeks: 13, WasStaffCopy: true, ClaimedDenial: true),
            Denial
        );

        Assert.Equal(8, result.Percent);
        Assert.True(result.ClaimWithdrawn);
        Assert.Equal("إنذار غياب طالب", result.Title);
        Assert.StartsWith(
            "بلغت نسبة غياب مريم أحمد في سكشن S3 ٨٪ من الترم: ١ غياب من ١٣ أسبوع. راجع كشف الحضور.",
            result.Message
        );
        Assert.Contains("صُحّح هذا الإشعار", result.Message);
        Assert.Contains("لم تبلغ حد الحرمان", result.Message);
        Assert.DoesNotContain("جلسة", result.Message);
    }

    [Fact]
    public void A_student_notice_is_rewritten_in_the_second_person_and_its_claim_withdrawn()
    {
        var result = AttendanceNoticeRewrite.Rewrite(
            new OldNotice("مريم أحمد", "S3", Absent: 1, TeachingWeeks: 13, WasStaffCopy: false, ClaimedDenial: true),
            Denial
        );

        Assert.True(result.ClaimWithdrawn);
        Assert.Equal("تنبيه غياب", result.Title);
        Assert.StartsWith(
            "بلغت نسبة غيابك في سكشن S3: ١ غياب من ١٣ أسبوع = ٨٪ من الترم.",
            result.Message
        );
        Assert.DoesNotContain("مريم أحمد", result.Message);
        Assert.DoesNotContain("جلسة", result.Message);
    }

    [Fact]
    public void A_claim_that_still_holds_is_kept_with_the_corrected_figure()
    {
        var result = AttendanceNoticeRewrite.Rewrite(
            new OldNotice("أحمد محمود", "S3", Absent: 4, TeachingWeeks: 13, WasStaffCopy: true, ClaimedDenial: true),
            Denial
        );

        Assert.Equal(31, result.Percent);
        Assert.False(result.ClaimWithdrawn);
        Assert.Equal("إنذار حرمان طالب", result.Title);
        Assert.Equal(
            "وصل أحمد محمود إلى نطاق الحرمان في سكشن S3: ٤ غياب من ١٣ أسبوع = ٣١٪ من الترم."
                + " راجع كشف الحضور.",
            result.Message
        );
    }

    [Fact]
    public void No_rewritten_notice_carries_a_session_denominator_or_a_latin_digit()
    {
        foreach (var staff in new[] { true, false })
        {
            var result = AttendanceNoticeRewrite.Rewrite(
                new OldNotice("مريم أحمد", "S3", Absent: 1, TeachingWeeks: 13, staff, ClaimedDenial: true),
                Denial
            );

            Assert.DoesNotContain("جلسة", result.Message);
            Assert.DoesNotContain("من ٢ جلسة", result.Message);
            Assert.Contains("من ١٣ أسبوع", result.Message);
            Assert.DoesNotContain(
                result.Message.Replace("S3", "سكشن"),
                c => c is >= '0' and <= '9'
            );
        }
    }
}
