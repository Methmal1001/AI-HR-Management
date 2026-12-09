using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HRManagement.API.Configuration;

/// <summary>
/// Accepts clock times as "08:30", "08:30:00" or "8:30 AM" in request bodies (the default reader only takes "08:30:00").
/// Writes "HH:mm:ss" as before.
/// </summary>
public sealed class FlexibleTimeOnlyConverter : JsonConverter<TimeOnly>
{
    public override TimeOnly Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var text = reader.GetString();
        if (TimeOnly.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)) return time;
        throw new JsonException($"'{text}' is not a valid time. Use HH:mm, for example 08:30.");
    }

    public override void Write(Utf8JsonWriter writer, TimeOnly value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString("HH:mm:ss", CultureInfo.InvariantCulture));
}
