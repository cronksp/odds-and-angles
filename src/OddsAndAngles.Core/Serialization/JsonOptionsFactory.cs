using System.Text.Json;
using System.Text.Json.Serialization;

namespace OddsAndAngles.Core.Serialization;

public static class JsonOptionsFactory
{
    public static JsonSerializerOptions CreateDefault(bool indented = false)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = indented,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }
}
