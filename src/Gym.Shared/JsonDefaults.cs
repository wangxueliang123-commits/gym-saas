using System.Text.Json;

namespace Gym.Shared;

public static class JsonDefaults
{
    public static readonly JsonSerializerOptions Options = Create();

    public static void Apply(JsonSerializerOptions options)
    {
        options.Converters.Add(new LongStringJsonConverter());
        options.Converters.Add(new NullableLongStringJsonConverter());
        options.Converters.Add(new UtcInstantJsonConverter());
        options.Converters.Add(new NullableUtcInstantJsonConverter());
    }

    private static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        Apply(options);
        return options;
    }
}
