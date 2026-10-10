using Api.Common.Bases;
using Application.Features.Timetable;
using Domain.Modules.Venues;
using Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using static Domain.Modules.Identity.Permission;

namespace Api.Controllers.Sections;

[Route("api/timetable")]
public sealed class TimetableController(IMediator mediator) : ApiController(mediator)
{
    [HasPermission(Permissions.ScheduleSlots.View)]
    [HttpGet("ta/{taId:guid}")]
    public async Task<ActionResult<List<TaSchedule.Row>>> TaSchedule(
        Guid taId,
        [FromQuery] Guid? termId,
        [FromQuery] DayOfWeek? dayOfWeek,
        [FromQuery] TimeOnly? time,
        [FromQuery] TimeOnly? start,
        [FromQuery] TimeOnly? end,
        [FromQuery] DateOnly? date,
        CancellationToken ct
    ) =>
        await HandleAsync(
            new TaSchedule.Query(taId, termId, dayOfWeek, time, start, end, date),
            ct
        );

    [HasPermission(Permissions.ScheduleSlots.View)]
    [HttpGet("venue/{venueId:guid}")]
    public async Task<ActionResult<List<VenueSchedule.Row>>> VenueSchedule(
        Guid venueId,
        [FromQuery] Guid? termId,
        [FromQuery] DayOfWeek? dayOfWeek,
        [FromQuery] TimeOnly? time,
        [FromQuery] TimeOnly? start,
        [FromQuery] TimeOnly? end,
        [FromQuery] DateOnly? date,
        CancellationToken ct
    ) =>
        await HandleAsync(
            new VenueSchedule.Query(venueId, termId, dayOfWeek, time, start, end, date),
            ct
        );

    [HasPermission(Permissions.Sections.View)]
    [HttpGet("student/{studentId:guid}")]
    public async Task<ActionResult<List<StudentSchedule.Row>>> StudentSchedule(
        Guid studentId,
        [FromQuery] Guid? termId,
        [FromQuery] DayOfWeek? dayOfWeek,
        [FromQuery] TimeOnly? time,
        [FromQuery] TimeOnly? start,
        [FromQuery] TimeOnly? end,
        [FromQuery] DateOnly? date,
        CancellationToken ct
    ) =>
        await HandleAsync(
            new StudentSchedule.Query(studentId, termId, dayOfWeek, time, start, end, date),
            ct
        );

    [HasPermission(Permissions.ScheduleSlots.View)]
    [HttpGet("live")]
    public async Task<ActionResult<List<LiveCourses.Row>>> LiveCourses(
        [FromQuery] Guid? termId,
        [FromQuery] DayOfWeek? dayOfWeek,
        [FromQuery] TimeOnly? time,
        [FromQuery] TimeOnly? start,
        [FromQuery] TimeOnly? end,
        [FromQuery] DateOnly? date,
        CancellationToken ct
    ) =>
        await HandleAsync(
            new LiveCourses.Query(termId, dayOfWeek, time, start, end, date),
            ct
        );

    [HasPermission(Permissions.ScheduleSlots.View)]
    [HttpGet("free-venues")]    public async Task<ActionResult<List<FreeVenues.Row>>> FreeVenues(
        [FromQuery] List<DayOfWeek>? days,
        [FromQuery] TimeOnly? start,
        [FromQuery] TimeOnly? end,
        [FromQuery] Guid? termId,
        [FromQuery] VenueType? venueType,
        [FromQuery] int? minCapacity,
        CancellationToken ct
    ) =>
        await HandleAsync(
            new FreeVenues.Query(days, start, end, termId, venueType, minCapacity),
            ct
        );
}
