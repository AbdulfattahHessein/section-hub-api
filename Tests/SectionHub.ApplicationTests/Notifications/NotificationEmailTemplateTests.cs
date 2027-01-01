using Application.Modules.Notifications;
using Xunit;

namespace SectionHub.ApplicationTests.Notifications;

/// <summary>
/// Every notification email leaves in one wrapper: Arabic, right to left, under the faculty's
/// name. The rules pinned here are the ones a mailbox makes visible - the direction, the header,
/// and the fact that the message is text rather than markup.
/// </summary>
public sealed class NotificationEmailTemplateTests
{
    [Fact]
    public void The_page_is_arabic_and_right_to_left_under_the_faculty_header()
    {
        var html = NotificationEmailTemplate.Render("درجات بونص", "أُضيفت إليك 1 درجة بونص.");

        Assert.Contains("lang=\"ar\"", html, StringComparison.Ordinal);
        Assert.Contains("dir=\"rtl\"", html, StringComparison.Ordinal);
        Assert.Contains(NotificationEmailTemplate.FacultyName, html, StringComparison.Ordinal);
        Assert.Contains("درجات بونص", html, StringComparison.Ordinal);
        Assert.Contains("أُضيفت إليك 1 درجة بونص.", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Markup_in_the_message_is_shown_as_text_not_executed()
    {
        var html = NotificationEmailTemplate.Render("عنوان", "<script>alert(1)</script>");

        Assert.DoesNotContain("<script>", html, StringComparison.Ordinal);
        Assert.Contains("&lt;script&gt;", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Line_breaks_in_the_message_survive_as_breaks()
    {
        var html = NotificationEmailTemplate.Render("عنوان", "سطر أول\nسطر تاني");

        Assert.Contains("سطر أول<br />سطر تاني", html, StringComparison.Ordinal);
    }
}
