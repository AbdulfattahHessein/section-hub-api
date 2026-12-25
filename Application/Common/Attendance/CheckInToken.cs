using System.Security.Cryptography;
using System.Text;

namespace Application.Common.Attendance;

/// <summary>
/// The rotating code behind a QR check-in.
/// </summary>
/// <remarks>
/// A check-in window keeps a secret; the address in the QR is a public id plus a short code
/// derived from that secret and the current 30-second step. Forwarding the screenshot does
/// not help anyone: by the time it is opened the step has moved on, and the server accepts
/// only the current step and the one before it (so a scan at a boundary still works).
/// </remarks>
public static class CheckInToken
{
    private const int PublicIdLength = 6;
    private const int CodeLength = 8;

    /// <summary>The address segment a phone sends back: public id followed by the code.</summary>
    public static string Compose(
        string publicId,
        string secret,
        DateTimeOffset now,
        int stepSeconds = Domain.Modules.Attendance.AttendanceCheckInCode.StepSeconds
    ) => publicId + Code(secret, publicId, Step(now, stepSeconds));

    /// <summary>
    /// Which rotation the clock is in. The length comes from the attendance settings, so an
    /// administrator changing it changes what every live code is derived from.
    /// </summary>
    public static long Step(
        DateTimeOffset now,
        int stepSeconds = Domain.Modules.Attendance.AttendanceCheckInCode.StepSeconds
    ) => now.ToUnixTimeSeconds() / Math.Max(1, stepSeconds);

    /// <summary>
    /// Splits the scanned segment. A segment of the wrong shape is simply not one of ours —
    /// the caller answers "this code is not valid", not "your window expired".
    /// </summary>
    public static bool TrySplit(string? token, out string publicId, out string code)
    {
        publicId = string.Empty;
        code = string.Empty;

        var value = token?.Trim().ToUpperInvariant() ?? string.Empty;
        if (value.Length != PublicIdLength + CodeLength)
            return false;

        publicId = value[..PublicIdLength];
        code = value[PublicIdLength..];
        return true;
    }

    /// <summary>True for the current step and the one before it — the grace at the boundary.</summary>
    public static bool Matches(
        string secret,
        string publicId,
        string code,
        DateTimeOffset now,
        int stepSeconds = Domain.Modules.Attendance.AttendanceCheckInCode.StepSeconds
    )
    {
        var step = Step(now, stepSeconds);
        return string.Equals(code, Code(secret, publicId, step), StringComparison.Ordinal)
            || string.Equals(code, Code(secret, publicId, step - 1), StringComparison.Ordinal);
    }

    public static string NewSecret() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16));

    public static string NewPublicId() => Convert.ToHexString(RandomNumberGenerator.GetBytes(3));

    private static string Code(string secret, string publicId, long step)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes($"{publicId}:{step}"));
        return Convert.ToHexString(hash, 0, 4);
    }
}
