using Api.Common.Bases;
using Application.Modules.Grading.GradeRecords;
using Domain.Common;
using Domain.Modules.Identity;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Grading;

[Route("api/gradebook")]
public sealed class GradebookController(IMediator mediator) : ApiController(mediator)
{
    [HasPermission(Permissions.GradeRecords.View)]
    [HttpGet("offerings/{offeringId:guid}")]
    public async Task<ActionResult<GetGradebook.Response>> GetGradebook(
        Guid offeringId,
        [FromQuery] Guid? sectionId,
        CancellationToken ct
    ) => await HandleAsync(new GetGradebook.Query(offeringId, sectionId), ct);

    /// <summary>The whole sheet as a printable PDF, or as a workbook to keep.</summary>
    [HasPermission(Permissions.GradeRecords.View)]
    [HttpGet("offerings/{offeringId:guid}/report.pdf")]
    public async Task<ActionResult> DownloadReportPdf(
        Guid offeringId,
        [FromQuery] Guid? sectionId,
        CancellationToken ct
    ) => await ReportFile(offeringId, sectionId, ExportGradebookReport.ReportFormat.Pdf, ct);

    [HasPermission(Permissions.GradeRecords.View)]
    [HttpGet("offerings/{offeringId:guid}/report.xlsx")]
    public async Task<ActionResult> DownloadReportExcel(
        Guid offeringId,
        [FromQuery] Guid? sectionId,
        CancellationToken ct
    ) => await ReportFile(offeringId, sectionId, ExportGradebookReport.ReportFormat.Excel, ct);

    private async Task<ActionResult> ReportFile(
        Guid offeringId,
        Guid? sectionId,
        ExportGradebookReport.ReportFormat format,
        CancellationToken ct
    )
    {
        var result = await Mediator.Send(
            new ExportGradebookReport.Query(offeringId, sectionId, format),
            ct
        );
        if (result.IsFailed)
            return ApiResult(Result.Failure(result.Error));

        return File(result.Value.Content, result.Value.ContentType, result.Value.FileName);
    }

    [HasPermission(Permissions.GradeRecords.View)]
    [HttpGet("offerings/{offeringId:guid}/students/{studentId:guid}")]
    public async Task<ActionResult<GetTranscript.Response>> GetTranscript(
        Guid offeringId,
        Guid studentId,
        CancellationToken ct
    ) => await HandleAsync(new GetTranscript.Query(offeringId, studentId), ct);

    [HasPermission(Permissions.GradeRecords.View)]
    [HttpGet("offerings/{offeringId:guid}/students/{studentId:guid}/transcript.pdf")]
    public async Task<ActionResult> DownloadTranscript(
        Guid offeringId,
        Guid studentId,
        CancellationToken ct
    )
    {
        var result = await Mediator.Send(new GetTranscriptPdf.Query(offeringId, studentId), ct);
        if (result.IsFailed)
            return ApiResult(Result.Failure(result.Error));

        return File(result.Value.Content, result.Value.ContentType, result.Value.FileName);
    }

    [HasPermission(Permissions.GradeRecords.Update)]
    [HttpPut("records")]
    public async Task<ActionResult> UpsertRecord(Upsert.Command command, CancellationToken ct) =>
        await HandleNoContentAsync(command, ct);

    [HasPermission(Permissions.Bonus.Create)]
    [HttpPost("bonus")]
    public async Task<ActionResult<BaseResponse>> GrantBonus(
        GrantBonus.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HasPermission(Permissions.Bonus.Delete)]
    [HttpDelete("bonus/{id:guid}")]
    public async Task<ActionResult> RevokeBonus(Guid id, CancellationToken ct) =>
        await HandleNoContentAsync(new RevokeBonus.Command(id), ct);
}
