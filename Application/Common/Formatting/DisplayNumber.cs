using System.Globalization;

namespace Application.Common.Formatting;

/// <summary>
/// How a number reaches a page. The owner's decision (28 Dec 2026) is Latin numerals on every
/// page, so numbers are formatted invariantly and never through a culture that might substitute
/// Arabic-Indic digits. Text stays Arabic; only the glyphs change.
/// </summary>
public static class DisplayNumber
{
    public static string Of(int value) => value.ToString(CultureInfo.InvariantCulture);

    public static string Of(string value) => value;
}
