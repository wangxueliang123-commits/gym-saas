using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Gym.Shared;

public sealed class UtcInstantJsonConverter : JsonConverter<DateTime>
{
    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
            throw new JsonException("时间必须是字符串");
        return UtcInstant.Parse(reader.GetString());
    }

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options) =>
        writer.WriteStringValue(UtcInstant.Format(value));
}

public sealed class NullableUtcInstantJsonConverter : JsonConverter<DateTime?>
{
    public override DateTime? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
            return null;
        if (reader.TokenType != JsonTokenType.String)
            throw new JsonException("时间必须是字符串");
        var text = reader.GetString();
        return string.IsNullOrWhiteSpace(text) ? null : UtcInstant.Parse(text);
    }

    public override void Write(Utf8JsonWriter writer, DateTime? value, JsonSerializerOptions options)
    {
        if (value is null)
            writer.WriteNullValue();
        else
            writer.WriteStringValue(UtcInstant.Format(value.Value));
    }
}

public static class UtcInstant
{
    public static DateTime Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new JsonException("时间不能为空");
        var trimmed = text.Trim();
        if (trimmed.Length == 10 && trimmed[4] == '-' && trimmed[7] == '-')
        {
            if (!DateTime.TryParseExact(trimmed, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                throw new JsonException("时间格式无效");
            return DateTime.SpecifyKind(date, DateTimeKind.Unspecified);
        }

        if (HasExplicitOffset(trimmed))
        {
            if (!DateTimeOffset.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var instant))
                throw new JsonException("时间格式无效");
            return instant.UtcDateTime;
        }

        var wall = trimmed;
        if (!DateTime.TryParse(wall, CultureInfo.InvariantCulture, DateTimeStyles.None, out var china))
            throw new JsonException("时间格式无效");
        return AppClock.ChinaToUtc(DateTime.SpecifyKind(china, DateTimeKind.Unspecified));
    }

    public static string Format(DateTime value)
    {
        var utc = value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };
        return utc.ToString("yyyy-MM-ddTHH:mm:ss.FFFFFFF'Z'", CultureInfo.InvariantCulture);
    }

    private static bool HasExplicitOffset(string text)
    {
        if (text.EndsWith("Z", StringComparison.OrdinalIgnoreCase))
            return true;
        var sign = text.LastIndexOfAny(['+', '-']);
        return sign > 10;
    }
}
