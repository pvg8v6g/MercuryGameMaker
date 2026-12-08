using GameLibrary.Models;

namespace GameLibrary.Dialogue;

/// <summary>
/// Answers the value tags and speakers of a Dialogue block. The engine answers from the game state, the editor from
/// the database plus the preview's test values. Nesting, fallbacks, on / off words, number separators and conditions
/// are handled by DialogueValues, so an implementation only looks things up.
/// </summary>
public interface IDialogueValues
{
    /// <summary>
    /// The value behind a tag, with its name already worked out (a nested tag is answered first). The name is a
    /// database name or Id. Return null when the thing doesn't exist (a misspelt name, an Id that isn't there), and an
    /// empty value for a variable that hasn't been set. Switches answer "on" or "off".
    /// </summary>
    DialogueValue? Value(string kind, string? name, string? property);

    /// <summary>An actor by name or database Id, null when there's no such actor (the speaker is then a free speaker).</summary>
    DialogueActor? Actor(string nameOrId);
}

/// <summary>
/// A tag's value: its text as stored (not yet formatted) and the icon shown before it, when it has one. A list
/// ({received}) also has its parts, each with its own icon, which the window shows in place of the text.
/// </summary>
public sealed record DialogueValue(string Text, GameIcon? Icon = null, IReadOnlyList<DialogueValue>? Parts = null);

/// <summary>An actor as dialogue sees them: their current name (after renames) and their expression names in order.</summary>
public sealed record DialogueActor(Guid Guid, string Name, IReadOnlyList<string> Expressions);
