namespace GameLibrary.Models.Locations;

/// <summary>
/// Location tags (DialogueSystem.md 3.4): free text a game gives maps and map areas, such as camp, town or no_talk, so
/// talks can be kept to some places. Tags are matched ignoring capitals and the spaces around them. The editor shows a
/// list of tags as one line of text with commas between them.
/// </summary>
public static class LocationTags
{
    public static StringComparer Comparer => StringComparer.OrdinalIgnoreCase;

    /// <summary>The tags in a line of text: split on commas, trimmed, empty ones and repeats left out.</summary>
    public static List<string> Parse(string? text) =>
        [.. (text ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(Comparer)];

    public static string Join(IEnumerable<string> tags) => string.Join(", ", tags);

    /// <summary>Replaces the list's tags with the ones in the text.</summary>
    public static void Set(IList<string> tags, string? text)
    {
        tags.Clear();
        foreach (var tag in Parse(text)) tags.Add(tag);
    }
}
