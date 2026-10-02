using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using System.Text.Json;

namespace Database.Converters;

internal static class StringListJsonConverter
{
    public static ValueConverter<List<string>, string> Converter { get; } =
        new(
            v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
            v =>
                JsonSerializer.Deserialize<List<string>>(v, (JsonSerializerOptions?)null)
                ?? new List<string>()
        );

    public static ValueComparer<List<string>> Comparer { get; } =
        new(
            (c1, c2) => c1 != null && c2 != null && c1.SequenceEqual(c2),
            c => c.Aggregate(0, (a, v) => HashCode.Combine(a, v.GetHashCode())),
            c => c.ToList()
        );
}
