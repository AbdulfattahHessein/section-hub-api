using System.Globalization;
using Application.Common;
using Application.Common.CQRS;
using Application.Database;
using Application.Services.Reports;
using Domain.Common;
using Domain.Modules.Attendance;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Attendance.Attendance;

/// <summary>
/// The session sheet as a file a TA can print or hand in: the same rows the screen shows,
/// with the Arabic/RTL layout the paper expects.
/// </summary>
/// <remarks>
/// The rows come from <see cref="GetSessionAttendance"/> rather than a second query: a copy of
/// that read would be a second place for the sheet and the paper to disagree, and the access
/// rules (who may open this session at all) stay in one place.
/// </remarks>
public sealed class ExportSessionReport(
    ISender sender,
    IAppDbContext context,
    IPdfService pdf,
    IExcelService excel
) : IResultRequestHandler<ExportSessionReport.Query, FileDownloadResult>
{
    public enum ReportFormat
    {
        Pdf = 1,
        Excel = 2,
    }

    public sealed record Query(Guid SessionId, ReportFormat Format)
        : IResultRequest<FileDownloadResult>;

    public async Task<Result<FileDownloadResult>> Handle(
        Query query,
        CancellationToken ct = default
    )
    {
        var sheet = await sender.Send(new GetSessionAttendance.Query(query.SessionId), ct);
        if (sheet.IsFailed)
            return sheet.Error;

        var session = await context
            .ActualSectionSessions.AsNoTracking()
            .Where(s => s.Id == query.SessionId)
            .Select(s => new
            {
                CourseTitle = s.Section.CourseOffering.Course.Title,
                CourseCode = s.Section.CourseOffering.Course.Code,
                s.Section.SectionNumber,
                s.WeekNumber,
                s.Date,
                s.StartTime,
                s.EndTime,
                VenueName = s.Venue.Name,
                TaName = s.EffectiveTA.Name,
            })
            .SingleOrDefaultAsync(ct);

        if (session is null)
            return Domain.Modules.Identity.User.Errors.Forbidden();

        // A column nobody fills is width taken from the ones that matter, so the sheet is
        // assembled from cells and any column that stays empty for every row is dropped.
        var columns = new (string Header, Func<GetSessionAttendance.Response, string?> Cell)[]
        {
            ("الطالب", r => r.Name),
            ("الكود", r => r.UniversityCode),
            ("الحالة", r => StatusText(r.Status)),
            (
                "نسبة الحضور",
                r => r.Marked == 0 ? "—" : $"{r.Rate.ToString(CultureInfo.InvariantCulture)}%"
            ),
            ("عدد الغياب", r => r.Absent.ToString(CultureInfo.InvariantCulture)),
            ("سُجّل بواسطة", r => r.MarkedBy),
            (
                "وقت التسجيل",
                r =>
                    r.MarkedAt is null
                        ? null
                        : $"{ArabicDate(r.MarkedAt.Value.ToLocalTime())} {r.MarkedAt.Value.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture)}"

            ),
            ("ملاحظات", Note),
        };

        var cells = sheet
            .Value.Select(r => columns.Select(c => c.Cell(r) ?? string.Empty).ToList())
            .ToList();

        var keep = Enumerable
            .Range(0, columns.Length)
            .Where(i => cells.Any(row => !string.IsNullOrWhiteSpace(row[i])))
            .ToList();

        var headers = keep.Select(i => columns[i].Header).ToList();
        var rows = cells
            .Select(row => (IReadOnlyList<string?>)keep.Select(i => row[i]).ToList())
            .ToList();

        // A printable sheet is read by someone who was not at the session, so the totals the
        // screen shows in its cards travel with it — as a line under the table, not a row: a
        // summary counted as a student would make the sheet lie about its own length.
        var unmarked = sheet.Value.Count(r => r.Status is null);
        var totals =
            $"الإجمالي: {sheet.Value.Count} طالب — حاضر {sheet.Value.Count(r => r.Status == AttendanceStatus.Present)} · غائب {sheet.Value.Count(r => r.Status == AttendanceStatus.Absent)} · متأخر {sheet.Value.Count(r => r.Status == AttendanceStatus.Late)} · عذر {sheet.Value.Count(r => r.Status == AttendanceStatus.Excused)} · غير محدد {unmarked}";

        // The workbook keeps the totals as its last row: a spreadsheet is read by summing
        // columns, and a row is what a reader can select and reuse.
        var excelRows = rows
            .Append(
                (IReadOnlyList<string?>)
                    new[]
                    {
                        "الإجمالي",
                        string.Empty,
                        $"{sheet.Value.Count} طالب",
                        string.Empty,
                        string.Empty,
                        string.Empty,
                        string.Empty,
                        totals,
                    }
            )
            .ToList();

        // A bare "10:00-12:00" inside Arabic text renders bidi-flipped; the isolate keeps the
        // range reading left to right, in the order it was written.
        // One convention across the app: dates in Arabic-Indic digits, clock times in Latin
        // digits on the 24-hour clock. Mixed scripts in one sheet read as two sources.
        var timeRange = $"\u2066{session.StartTime:HH:mm}-{session.EndTime:HH:mm}\u2069";
        var title =
            $"كشف حضور {session.CourseTitle} ({session.CourseCode}) — {session.SectionNumber} | الأسبوع {session.WeekNumber} | {ArabicDate(session.Date)} {timeRange} | {session.VenueName} | {session.TaName}";

        var baseName =
            $"attendance-{session.CourseCode}-{session.SectionNumber}-W{session.WeekNumber}".Replace(' ', '-');

        return query.Format switch
        {
            ReportFormat.Excel => new FileDownloadResult(
                $"{baseName}.xlsx",
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                excel.CreateWorkbook($"W{session.WeekNumber}", headers, excelRows)
            ),
            _ => new FileDownloadResult(
                $"{baseName}.pdf",
                "application/pdf",
                pdf.CreateReport(title, headers, rows, totals)
            ),
        };
    }

    /// <summary>
    /// dd/MM/yyyy in Arabic-Indic digits. .NET's ar-EG culture does not substitute the digits on
    /// its own on Linux, so the mapping is explicit rather than hoped for.
    /// </summary>
    private static string ArabicDate(DateTimeOffset value) =>
        ToArabicDigits(value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture));

    private static string ArabicDate(DateOnly value) =>
        ToArabicDigits(value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture));

    private static string ToArabicDigits(string value)
    {
        Span<char> buffer = stackalloc char[value.Length];

        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            buffer[i] = c is >= '0' and <= '9' ? (char)('\u0660' + (c - '0')) : c;
        }

        return new string(buffer);
    }

    private static string StatusText(AttendanceStatus? status) =>
        status switch
        {
            AttendanceStatus.Present => "حاضر",
            AttendanceStatus.Absent => "غائب",
            AttendanceStatus.Late => "متأخر",
            AttendanceStatus.Excused => "عذر",
            _ => "غير محدد",
        };

    private static string Note(GetSessionAttendance.Response row)
    {
        if (!string.IsNullOrWhiteSpace(row.ExcusedReason))
            return row.ExcusedReason;

        // The same signal the screen draws in red: two students on one address is worth a
        // look, not a verdict, so the note says what was seen and nothing more.
        if (row.SharesCheckInIp)
            return "نفس الشبكة — تحقق";

        return row.IsGuest ? "ضيف" : string.Empty;
    }
}
