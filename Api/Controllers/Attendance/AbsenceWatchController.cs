using Api.Common.Bases;
using Application.Modules.Attendance.Watch;
using Domain.Common;
using Domain.Modules.Identity;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Attendance;

/// <summary>
/// The absence line, read from both sides: a student's own standing per section, and the
/// students who crossed it in the sections the caller teaches.
/// </summary>
[Route("api/attendance/absence-watch")]
public sealed class AbsenceWatchController(IMediator mediator) : ApiController(mediator)
{
    /// <summary>Strictly the caller's own attendance — same precedent as api/dashboard/student.</summary>
    [Authorize]
    [HttpGet]
    public async Task<ActionResult<GetStudentWatch.Response>> GetMine(CancellationToken ct) =>
        await HandleAsync(new GetStudentWatch.Query(), ct);

    [HasPermission(Permissions.Attendance.View)]
    [HttpGet("students")]
    public async Task<ActionResult<GetFlaggedStudents.Response>> GetFlagged(
        [FromQuery] bool facultyWide,
        CancellationToken ct
    ) => await HandleAsync(new GetFlaggedStudents.Query(facultyWide), ct);

    /// <summary>The same list as a printable PDF, scoped exactly like the list itself.</summary>
    [HasPermission(Permissions.Attendance.View)]
    [HttpGet("report.pdf")]
    public async Task<ActionResult> DownloadPdf(CancellationToken ct) =>
        await ReportFile(ExportAbsenceReport.ReportFormat.Pdf, ct);

    /// <summary>The same list as an Excel workbook.</summary>
    [HasPermission(Permissions.Attendance.View)]
    [HttpGet("report.xlsx")]
    public async Task<ActionResult> DownloadExcel(CancellationToken ct) =>
        await ReportFile(ExportAbsenceReport.ReportFormat.Excel, ct);

    /// <summary>The same list as a CSV file, for a spreadsheet that is not Excel.</summary>
    [HasPermission(Permissions.Attendance.View)]
    [HttpGet("report.csv")]
    public async Task<ActionResult> DownloadCsv(CancellationToken ct) =>
        await ReportFile(ExportAbsenceReport.ReportFormat.Csv, ct);

    private async Task<ActionResult> ReportFile(
        ExportAbsenceReport.ReportFormat format,
        CancellationToken ct
    )
    {
        var result = await Mediator.Send(new ExportAbsenceReport.Query(format), ct);
        if (result.IsFailed)
            return ApiResult(Result.Failure(result.Error));

        return File(result.Value.Content, result.Value.ContentType, result.Value.FileName);
    }
}
