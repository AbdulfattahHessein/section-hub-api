namespace Application.Common.Formatting;

/// <summary>
/// Numbers written the way an Arabic page says them. Notification text is composed on the server,
/// where the front's digit pipe cannot reach, and a message that says "15%" next to a screen that
/// says "١٥٪" reads like two different numbers.
/// </summary>
public static class ArabicDigits
{
    private static readonly char[] Digits = ['٠', '١', '٢', '٣', '٤', '٥', '٦', '٧', '٨', '٩'];

    public static string Of(int value) => Of(value.ToString(System.Globalization.CultureInfo.InvariantCulture));

    public static string Of(string value)
    {
        var chars = value.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
            if (chars[i] is >= '0' and <= '9')
                chars[i] = Digits[chars[i] - '0'];
        return new string(chars);
    }
}
