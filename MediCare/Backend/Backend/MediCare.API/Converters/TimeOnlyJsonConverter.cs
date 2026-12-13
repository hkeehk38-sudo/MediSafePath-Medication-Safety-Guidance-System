using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MediCare.API.Converters;

/// <summary>
/// محول مخصص لـ <see cref="TimeOnly"/> يدعم استقبال الوقت بصيغة "HH:mm" أو "HH:mm:ss"
/// عبر JSON، حتى لا يفشل الربط عند إرسال الواجهة الأمامية للوقت بدون ثواني.
/// </summary>
public sealed class TimeOnlyJsonConverter : JsonConverter<TimeOnly>
{
    private const string LongFormat = "HH:mm:ss";
    private const string ShortFormat = "HH:mm";

    public override TimeOnly Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        var value = reader.GetString();

        if (string.IsNullOrWhiteSpace(value))
        {
            throw new JsonException("Time value cannot be empty.");
        }

        if (TimeOnly.TryParseExact(
                value,
                new[] { LongFormat, ShortFormat },
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var time))
        {
            return time;
        }

        throw new JsonException(
            $"Unable to convert \"{value}\" to TimeOnly. Expected formats: {LongFormat} or {ShortFormat}.");
    }

    public override void Write(
        Utf8JsonWriter writer,
        TimeOnly value,
        JsonSerializerOptions options)
    {
        writer.WriteStringValue(value.ToString(LongFormat, CultureInfo.InvariantCulture));
    }
}
