using Application.Common.Attendance;
using Application.Database;
using Domain.Modules.Attendance;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Attendance.CheckIn;

/// <summary>
/// What the TA's screen needs to draw the QR panel: the code, the address a phone should open,
/// and how many of the roster have already confirmed.
/// </summary>
public sealed record CheckInCodeState
{
    public required bool IsOpen { get; init; }
    public string? Token { get; init; }
    public string? Path { get; init; }
    public string? Url { get; init; }
    public string? QrDataUri { get; init; }
    public DateTimeOffset? ExpiresAt { get; init; }

    /// <summary>When the code on screen stops being the current one, so the panel can count down.</summary>
    public DateTimeOffset? RotatesAt { get; init; }

    /// <summary>The rotation length in seconds, so the countdown knows its full bar.</summary>
    public int RotateSeconds { get; init; }

    /// <summary>True while the TA has stopped the rotation: the code holds until they resume.</summary>
    public bool IsRotationPaused { get; init; }
    public int CheckedIn { get; init; }
    public int Roster { get; init; }
}

internal static class CheckInCodes
{
    /// <summary>
    /// The QR has to carry an absolute address, and the phone that scans it is not the machine
    /// that issued it — so the origin comes from the caller's request, not from the token.
    /// </summary>
    public static string AddressOf(
        AttendanceCheckInCode code,
        DateTimeOffset now,
        string? publicBaseUrl,
        int rotateSeconds = AttendanceCheckInCode.StepSeconds
    )
    {
        var path = $"/check-in/{CheckInToken.Compose(code.PublicId, code.Token, now, rotateSeconds)}";
        var origin = publicBaseUrl?.Trim().TrimEnd('/');
        return string.IsNullOrEmpty(origin) ? path : origin + path;
    }

    /// <summary>
    /// The end of the current step. The code derives from a 30-second step, so the next one
    /// starts exactly when this one ends — the panel counts down to that instant and asks again.
    /// </summary>
    private static DateTimeOffset NextRotation(DateTimeOffset now, int rotateSeconds)
    {
        var stepSeconds = Math.Max(1, rotateSeconds);
        var step = CheckInToken.Step(now, stepSeconds);
        return DateTimeOffset.FromUnixTimeSeconds((step + 1) * stepSeconds);
    }

    public static async Task<CheckInCodeState> BuildAsync(
        IAppDbContext context,
        Guid sessionId,
        Guid sectionId,
        AttendanceCheckInCode? code,
        string? publicBaseUrl,
        DateTimeOffset now,
        int rotateSeconds,
        CancellationToken ct
    )
    {
        var roster = await context.SectionEnrollments.CountAsync(
            x => x.SectionId == sectionId,
            ct
        );
        // A confirmation counts if the row carries the QR source, even in the case where a later
        // TA edit cleared the timestamp: the student did confirm, and the panel is counting
        // confirmations, not timestamps.
        var checkedIn = await context.AttendanceRecords.CountAsync(
            x =>
                x.ActualSectionSessionId == sessionId
                && (x.CheckedInAt != null || x.Source == AttendanceSource.Qr),
            ct
        );

        if (code is null || !code.IsLive(now))
            return new CheckInCodeState { IsOpen = false, CheckedIn = checkedIn, Roster = roster };

        // A paused code is derived from the instant it was paused, not from the clock, so the
        // QR the room is looking at keeps working until the TA starts the rotation again.
        var paused = code.PausedAt is { } at;
        var shownAt = code.PausedAt ?? now;

        var url = AddressOf(code, shownAt, publicBaseUrl, rotateSeconds);
        var path = url.StartsWith("http", StringComparison.OrdinalIgnoreCase)
            ? new Uri(url).AbsolutePath
            : url;

        return new CheckInCodeState
        {
            IsOpen = true,
            Token = CheckInToken.Compose(code.PublicId, code.Token, shownAt, rotateSeconds),
            Path = path,
            Url = url,
            QrDataUri = QrCodes.SvgDataUri(url),
            ExpiresAt = code.ExpiresAt,
            RotatesAt = paused ? null : NextRotation(now, rotateSeconds),
            RotateSeconds = Math.Max(1, rotateSeconds),
            IsRotationPaused = paused,
            CheckedIn = checkedIn,
            Roster = roster,
        };
    }
}
