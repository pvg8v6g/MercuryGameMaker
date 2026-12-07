namespace GameLibrary.Models.Actions;

/// <summary>
/// Change Influence (DialogueSystem.md 3.2): moves an actor's influence up or down by an amount, kept inside its range,
/// and shows "Rusk approves." when the note is on. Works on any page, not only in conversations.
/// </summary>
public partial class ChangeInfluenceAction : PageAction
{
    public Guid? ActorId
    {
        get;
        set => SetField(ref field, value);
    }

    public string? ActorName
    {
        get;
        set => SetField(ref field, value);
    }

    public int Amount
    {
        get;
        set => SetField(ref field, value);
    }

    public bool ShowNote
    {
        get;
        set => SetField(ref field, value);
    } = true;

    public override string ToString() => $"Change Influence: {ActorName ?? "(no actor)"} {(Amount >= 0 ? "+" : string.Empty)}{Amount}";
}
