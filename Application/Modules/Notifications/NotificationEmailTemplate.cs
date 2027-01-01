using System.Net;

namespace Application.Modules.Notifications;

/// <summary>
/// The one shape every notification email goes out in: Arabic, right to left, under the faculty's
/// name, so a notice read in a mailbox looks like the notice read in the app instead of one
/// escaped paragraph with no sender and no direction.
/// </summary>
/// <remarks>
/// A mail client is not a browser: the layout is one block with inline styles and no external
/// images, script or stylesheet, because a client that blocks them would leave a bare page. The
/// only things that vary are the title and the message; the message is free text that mixes names
/// and numbers, so it is encoded and its line breaks become breaks rather than being lost.
/// </remarks>
public static class NotificationEmailTemplate
{
    /// <summary>
    /// The faculty these notices are sent in the name of. One constant, so a deployment for
    /// another faculty changes one line rather than every message.
    /// </summary>
    public const string FacultyName = "كلية الحاسبات والمعلومات — قنا";

    /// <summary>The product name the footer signs with.</summary>
    public const string ProductName = "SectionHub";

    public static string Render(string title, string message)
    {
        var safeTitle = WebUtility.HtmlEncode(title);
        var safeMessage = WebUtility.HtmlEncode(message).Replace("\n", "<br />", StringComparison.Ordinal);

        return $"""
            <!DOCTYPE html>
            <html lang="ar" dir="rtl">
            <head>
            <meta charset="utf-8" />
            <meta name="viewport" content="width=device-width, initial-scale=1" />
            <title>{safeTitle}</title>
            </head>
            <body style="margin:0;padding:0;background:#f3f4f6;">
            <div dir="rtl" style="max-width:600px;margin:0 auto;padding:24px 16px;font-family:'Segoe UI',Tahoma,Arial,sans-serif;color:#1f2937;">
            <div style="background:#0f4c81;color:#ffffff;padding:16px 20px;border-radius:10px 10px 0 0;">
            <p style="margin:0;font-size:12px;letter-spacing:.5px;opacity:.85;">{ProductName}</p>
            <p style="margin:6px 0 0;font-size:17px;font-weight:700;">{FacultyName}</p>
            </div>
            <div style="background:#ffffff;padding:20px;border:1px solid #e5e7eb;border-top:0;border-radius:0 0 10px 10px;">
            <h1 style="margin:0 0 12px;font-size:18px;font-weight:700;color:#0f4c81;">{safeTitle}</h1>
            <p style="margin:0;font-size:15px;line-height:1.9;color:#1f2937;">{safeMessage}</p>
            </div>
            <p style="margin:12px 0 0;font-size:12px;line-height:1.7;color:#6b7280;text-align:center;">
            رسالة تلقائية من {ProductName} — لا ترد على هذا البريد.<br />
            تقدر توقف إشعارات البريد من إعدادات الإشعارات في المنصة.
            </p>
            </div>
            </body>
            </html>
            """;
    }
}
