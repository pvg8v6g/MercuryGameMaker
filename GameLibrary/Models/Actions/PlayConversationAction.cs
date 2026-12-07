namespace GameLibrary.Models.Actions;

/// <summary>
/// Plays a conversation (DialogueSystem.md 3.2), so cutscenes and map events can use talks from the Conversations
/// database. Either one conversation by Key, played whatever its conditions say, or the first of a list whose
/// conditions pass and whose people are all in the party, for scene payoffs such as Rusk's four versions of his last
/// words. Conversations are named by Key, the readable id scripts use.
/// </summary>
public partial class PlayConversationAction : PageAction
{
    public string? Key
    {
        get;
        set => SetField(ref field, value);
    }

    // plays the first of Keys that matches, instead of Key
    public bool FirstMatching
    {
        get;
        set => SetField(ref field, value);
    }

    public List<string> Keys { get; init; } = [];

    public override string ToString() => FirstMatching
        ? $"Play Conversation: first matching of {string.Join(", ", Keys)}"
        : $"Play Conversation: {(string.IsNullOrWhiteSpace(Key) ? "(none)" : Key)}";
}
