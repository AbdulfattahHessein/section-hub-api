using Api.Common.Bases;
using Application.Common;
using Application.Modules.Attendance.Attendance;
using Application.Modules.Attendance.CheckIn;
using Domain.Common;
using Domain.Modules.Identity;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Api.Controllers.Attendance;

[Route("api/attendance")]
public sealed class AttendanceController(IMediator mediator) : ApiController(mediator)
{
    [HasPermission(Permissions.Attendance.Create)]
    [HttpPost("mark")]
    public async Task<ActionResult<BaseResponse>> Mark(
        Mark.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HasPermission(Permissions.Attendance.Create)]
    [HttpPost("sessions/{sessionId:guid}/marks")]
    public async Task<ActionResult<SaveSessionAttendance.Response>> SaveSessionMarks(
        Guid sessionId,
        SaveSessionAttendance.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { SessionId = sessionId }, ct);

    [HasPermission(Permissions.Attendance.Create)]
    [HttpPost("sessions/{sessionId:guid}/mark-all-present")]
    public async Task<ActionResult<MarkAllPresent.Response>> MarkAllPresent(
        Guid sessionId,
        CancellationToken ct
    ) => await HandleAsync(new MarkAllPresent.Command(sessionId), ct);

    [HasPermission(Permissions.Attendance.Create)]
    [HttpPost("sessions/{sessionId:guid}/close")]
    public async Task<ActionResult<BaseResponse>> CloseSession(
        Guid sessionId,
        CancellationToken ct
    ) => await HandleAsync(new CloseSessionAttendance.Command(sessionId), ct);

    [HasPermission(Permissions.Attendance.Create)]
    [HttpPost("sessions/{sessionId:guid}/reopen")]
    public async Task<ActionResult<BaseResponse>> ReopenSession(
        Guid sessionId,
        ReopenSessionAttendance.Command command,
        CancellationToken ct
    ) => await HandleAsync(command with { SessionId = sessionId }, ct);

    [HasPermission(Permissions.Attendance.View)]
    [HttpGet("sessions/{sessionId:guid}")]
    public async Task<ActionResult<List<GetSessionAttendance.Response>>> GetSessionAttendance(
        Guid sessionId,
        CancellationToken ct
    ) => await HandleAsync(new GetSessionAttendance.Query(sessionId), ct);

    /// <summary>The sheet as a printable file: the same rows the screen shows, RTL.</summary>
    [HasPermission(Permissions.Attendance.View)]
    [HttpGet("sessions/{sessionId:guid}/report.pdf")]
    public async Task<ActionResult> DownloadReportPdf(Guid sessionId, CancellationToken ct) =>
        await ReportFile(sessionId, ExportSessionReport.ReportFormat.Pdf, ct);

    /// <summary>The same sheet as an Excel workbook for a TA's own records.</summary>
    [HasPermission(Permissions.Attendance.View)]
    [HttpGet("sessions/{sessionId:guid}/report.xlsx")]
    public async Task<ActionResult> DownloadReportExcel(Guid sessionId, CancellationToken ct) =>
        await ReportFile(sessionId, ExportSessionReport.ReportFormat.Excel, ct);

    /// <summary>The whole-term sheet for one section, as a printable file.</summary>
    [HasPermission(Permissions.Attendance.View)]
    [HttpGet("sections/{sectionId:guid}/sheet.pdf")]
    public async Task<ActionResult> DownloadSectionSheetPdf(Guid sectionId, CancellationToken ct) =>
        await SectionSheetFile(sectionId, ExportSectionSheet.ReportFormat.Pdf, ct);

    /// <summary>The same sheet as a workbook, for a TA who keeps their own totals.</summary>
    [HasPermission(Permissions.Attendance.View)]
    [HttpGet("sections/{sectionId:guid}/sheet.xlsx")]
    public async Task<ActionResult> DownloadSectionSheetExcel(Guid sectionId, CancellationToken ct) =>
        await SectionSheetFile(sectionId, ExportSectionSheet.ReportFormat.Excel, ct);

    private async Task<ActionResult> SectionSheetFile(
        Guid sectionId,
        ExportSectionSheet.ReportFormat format,
        CancellationToken ct
    )
    {
        var result = await Mediator.Send(new ExportSectionSheet.Query(sectionId, format), ct);
        if (result.IsFailed)
            return ApiResult(Result.Failure(result.Error));

        return File(result.Value.Content, result.Value.ContentType, result.Value.FileName);
    }

    private async Task<ActionResult> ReportFile(
        Guid sessionId,
        ExportSessionReport.ReportFormat format,
        CancellationToken ct
    )
    {
        var result = await Mediator.Send(new ExportSessionReport.Query(sessionId, format), ct);
        if (result.IsFailed)
            return ApiResult(Result.Failure(result.Error));

        return File(result.Value.Content, result.Value.ContentType, result.Value.FileName);
    }

    /// <summary>
    /// Sends the absence warnings the current numbers justify. The live engine warns on the
    /// crossing, which only a person's mark creates; a seed, an import or a correction has no
    /// crossing, so this pass is how those students hear about it.
    /// </summary>
    [HasPermission(Permissions.Attendance.Settings)]
    [HttpPost("warnings/recompute")]
    public async Task<ActionResult<Application.Modules.Attendance.Warnings.RecomputeAbsenceWarnings.Response>> RecomputeWarnings(
        [FromBody] Application.Modules.Attendance.Warnings.RecomputeAbsenceWarnings.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    /// <summary>
    /// The weekly absence-warning pass, as the schedule sees it: when it next runs, when it last
    /// ran and whether a term is running now.
    /// </summary>
    [HasPermission(Permissions.Attendance.Settings)]
    [HttpGet("warnings/schedule")]
    public ActionResult<object> WarningSchedule(
        [FromServices] Api.Background.AbsenceWarningRunner runner
    )
    {
        var marker = runner.ReadMarker();
        var now = DateTimeOffset.UtcNow;

        return Ok(
            new
            {
                day = "Friday",
                hourLocal = Application.Modules.Attendance.Warnings.AbsenceWarningSchedule.RunHourLocal,
                timeZone = Application.Modules.Attendance.Warnings.AbsenceWarningSchedule.Zone.Id,
                nextRunAt = Application.Modules.Attendance.Warnings.AbsenceWarningSchedule.NextRun(now),
                lastRunOn = marker?.LastRunOn,
                lastRunAt = marker?.LastRunAt,
                lastSent = marker?.WarningsSent ?? 0,
                lastTrigger = marker?.Trigger,
            }
        );
    }

    /// <summary>
    /// Runs the pass now, whatever the day: the schedule's own code path, so proving it does not
    /// mean waiting for a Friday. Idempotent, so a second call reports nothing new.
    /// </summary>
    [HasPermission(Permissions.Attendance.Settings)]
    [HttpPost("warnings/run-now")]
    public async Task<ActionResult<object>> RunWarningsNow(
        [FromServices] Api.Background.AbsenceWarningRunner runner,
        CancellationToken ct
    )
    {
        var outcome = await runner.RunAsync(force: true, trigger: "manual", ct);
        return Ok(outcome);
    }

    /// <summary>Opens QR check-in (or rotates the code if one is already live).</summary>
    [HasPermission(Permissions.Attendance.Create)]
    [HttpPost("sessions/{sessionId:guid}/check-in-code")]
    public async Task<ActionResult<CheckInCodeState>> OpenCheckIn(
        Guid sessionId,
        CancellationToken ct
    ) => await HandleAsync(new OpenCheckInCode.Command(sessionId, PublicOrigin()), ct);

    /// <summary>The code a session already has, so a reload keeps the QR on screen.</summary>
    [HasPermission(Permissions.Attendance.Create)]
    [HttpGet("sessions/{sessionId:guid}/check-in-code")]
    public async Task<ActionResult<CheckInCodeState>> GetCheckIn(
        Guid sessionId,
        CancellationToken ct
    ) => await HandleAsync(new GetCheckInState.Query(sessionId, PublicOrigin()), ct);

    public sealed record RotationBody(bool Paused);

    /// <summary>Stops or restarts the rotation of the live code.</summary>
    [HasPermission(Permissions.Attendance.Create)]
    [HttpPost("sessions/{sessionId:guid}/check-in-code/rotation")]
    public async Task<ActionResult<BaseResponse>> SetRotation(
        Guid sessionId,
        [FromBody] RotationBody body,
        CancellationToken ct
    ) => await HandleAsync(new SetRotationPause.Command(sessionId, body.Paused), ct);

    /// <summary>Ends QR check-in. Rows already confirmed stay on the sheet.</summary>
    [HasPermission(Permissions.Attendance.Create)]
    [HttpDelete("sessions/{sessionId:guid}/check-in-code")]
    public async Task<ActionResult<BaseResponse>> CloseCheckIn(
        Guid sessionId,
        CancellationToken ct
    ) => await HandleAsync(new RevokeCheckInCode.Command(sessionId), ct);

    /// <summary>
    /// The address a phone should open. The QR must be absolute and the phone is not the caller,
    /// so it is built here: behind the hosting proxy the request can arrive as http, while the
    /// only address students can reach is https.
    /// </summary>
    private string PublicOrigin()
    {
        var host = Request.Host;
        var isLocal =
            host.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
            || host.Host == "127.0.0.1"
            || host.Host == "::1";

        var scheme = isLocal ? Request.Scheme : "https";

        return $"{scheme}://{host.Value}";
    }
}
