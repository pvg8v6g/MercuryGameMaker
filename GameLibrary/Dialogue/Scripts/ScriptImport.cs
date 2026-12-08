using GameLibrary.Models.Conversations;

namespace GameLibrary.Dialogue.Scripts;

/// <summary>
/// What a talk script turned into: its conversations, in the order they were written, and anything worth knowing
/// about them. A warning means something didn't come across (an unknown face, a condition a script can't say); a
/// note is information only, such as the keys made up for a scene payoff.
/// </summary>
public sealed class ScriptImport
{
    public List<Conversation> Talks { get; } = [];

    public List<ScriptNote> Notes { get; } = [];

    public IEnumerable<ScriptNote> Warnings => Notes.Where(x => x.IsWarning);
}

// Line is the script's line number (from 1), Key the talk it's about (empty for the file as a whole)
public sealed record ScriptNote(int Line, string? Key, string Message, bool IsWarning = true)
{
    public override string ToString() => Key is { Length: > 0 } ? $"Line {Line} ({Key}): {Message}" : $"Line {Line}: {Message}";
}
