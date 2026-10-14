using System.Text.Json;
using Gym.Shared;

namespace Gym.Domain.Rules;

public sealed record StoreRuleSet(int CancelLeadHours, int CheckinLeadMinutes, bool KeepTimesOnNoShow, int LeaveMaxDays)
{
    public static StoreRuleSet Default { get; } = new(2, 30, true, 30);

    public static StoreRuleSet Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return Default;
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            return new StoreRuleSet(
                ReadInt(root, "cancelLeadHours", Default.CancelLeadHours, 0, 72),
                ReadInt(root, "checkinLeadMinutes", Default.CheckinLeadMinutes, 0, 240),
                ReadBool(root, "keepTimesOnNoShow", Default.KeepTimesOnNoShow),
                ReadInt(root, "leaveMaxDays", Default.LeaveMaxDays, 0, 365));
        }
        catch (JsonException)
        {
            return Default;
        }
    }

    public string ToJson() => JsonSerializer.Serialize(new
    {
        cancelLeadHours = CancelLeadHours,
        checkinLeadMinutes = CheckinLeadMinutes,
        keepTimesOnNoShow = KeepTimesOnNoShow,
        leaveMaxDays = LeaveMaxDays
    }, JsonDefaults.Options);

    private static int ReadInt(JsonElement root, string name, int fallback, int min, int max)
    {
        if (!root.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var number))
            return fallback;
        return Math.Clamp(number, min, max);
    }

    private static bool ReadBool(JsonElement root, string name, bool fallback)
    {
        if (!root.TryGetProperty(name, out var value) || value.ValueKind is not JsonValueKind.True and not JsonValueKind.False)
            return fallback;
        return value.GetBoolean();
    }
}
