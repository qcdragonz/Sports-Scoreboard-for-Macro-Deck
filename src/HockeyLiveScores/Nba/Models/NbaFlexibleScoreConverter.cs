using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HockeyLiveScores.Nba.Models;

/// <summary>
/// ESPN uses different shapes for the same competitor score field. The daily scoreboard usually
/// sends a string, while the team schedule sends an object such as
/// <c>{"value":103.0,"displayValue":"103"}</c>. Both are valid provider responses, so the score is
/// normalized to the string the rest of the plugin already parses and displays.
/// </summary>
internal sealed class NbaFlexibleScoreConverter : JsonConverter<string?>
{
    public override string? Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        return ReadElement(document.RootElement);
    }

    public override void Write(
        Utf8JsonWriter writer,
        string? value,
        JsonSerializerOptions options)
    {
        if (value is null)
        {
            writer.WriteNullValue();
        }
        else
        {
            writer.WriteStringValue(value);
        }
    }

    private static string? ReadElement(JsonElement element) =>
        element.ValueKind switch
        {
            JsonValueKind.String => Clean(element.GetString()),
            JsonValueKind.Number => NumberText(element),
            JsonValueKind.Object => ReadObject(element),
            JsonValueKind.Null or JsonValueKind.Undefined => null,
            // A score that is an array, boolean or other unexpected shape is treated as unavailable
            // instead of leaking a serialized JSON fragment into the UI.
            _ => null,
        };

    private static string? ReadObject(JsonElement element)
    {
        if (TryGetProperty(element, "displayValue", out var displayValue))
        {
            var display = ReadScalar(displayValue);
            if (!string.IsNullOrWhiteSpace(display))
            {
                return display;
            }
        }

        if (TryGetProperty(element, "value", out var value))
        {
            return ReadScalar(value);
        }

        return null;
    }

    private static bool TryGetProperty(JsonElement element, string name, out JsonElement value)
    {
        if (element.TryGetProperty(name, out value))
        {
            return true;
        }

        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        value = default;
        return false;
    }

    private static string? ReadScalar(JsonElement element) =>
        element.ValueKind switch
        {
            JsonValueKind.String => Clean(element.GetString()),
            JsonValueKind.Number => NumberText(element),
            _ => null,
        };

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string NumberText(JsonElement element)
    {
        if (element.TryGetInt64(out var integer))
        {
            return integer.ToString(CultureInfo.InvariantCulture);
        }

        if (element.TryGetDecimal(out var decimalValue)
            && decimalValue == decimal.Truncate(decimalValue))
        {
            return decimal.Truncate(decimalValue).ToString(CultureInfo.InvariantCulture);
        }

        return element.GetDouble().ToString("0.###", CultureInfo.InvariantCulture);
    }
}
