using System.Collections.ObjectModel;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using GameLibrary.Models.Actions;

namespace GameLibrary.Services.Json;

/// <summary>
/// Reads a list of page actions, leaving out any action whose type no longer exists (the old Show Text, Show Choices,
/// Input Number and Select Item), so a page that used one still loads. The rest of the page is kept as it was.
/// </summary>
public class PageActionListConverter : JsonConverter<ObservableCollection<PageAction>>
{
    private const string TypeProperty = "@type";

    // the type names PageAction knows, read from its JsonDerivedType attributes so a new action needs no change here
    private static readonly HashSet<string> KnownTypes =
    [
        .. typeof(PageAction).GetCustomAttributes<JsonDerivedTypeAttribute>()
            .Select(x => x.TypeDiscriminator as string)
            .OfType<string>()
    ];

    public override ObservableCollection<PageAction> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        ObservableCollection<PageAction> actions = [];
        if (reader.TokenType == JsonTokenType.Null) return actions;
        if (reader.TokenType != JsonTokenType.StartArray) throw new JsonException("Expected a list of page actions.");

        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            using var document = JsonDocument.ParseValue(ref reader);
            var element = document.RootElement;
            if (element.ValueKind != JsonValueKind.Object
                || !element.TryGetProperty(TypeProperty, out var type)
                || type.ValueKind != JsonValueKind.String
                || !KnownTypes.Contains(type.GetString()!))
            {
                continue;
            }

            if (element.Deserialize<PageAction>(options) is { } action) actions.Add(action);
        }

        return actions;
    }

    public override void Write(Utf8JsonWriter writer, ObservableCollection<PageAction> value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        foreach (var action in value)
        {
            JsonSerializer.Serialize(writer, action, options);
        }

        writer.WriteEndArray();
    }
}
