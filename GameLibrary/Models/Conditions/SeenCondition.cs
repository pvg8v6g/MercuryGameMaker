namespace GameLibrary.Models.Conditions;

/// <summary>
/// Whether a conversation has been seen (DialogueSystem.md 3.3): played to its end at least once. Seen off means "not
/// seen yet". Conversations are named by Key.
/// </summary>
public partial class SeenCondition : Condition
{
    public string? Key
    {
        get;
        set => SetField(ref field, value);
    }

    public bool Seen
    {
        get;
        set => SetField(ref field, value);
    } = true;

    public override string ToString() => $"Conversation {(Seen ? "seen" : "not seen")}: {Key}";
}
