using GameLibrary.Enumerations;

namespace GameLibrary.Models.Actions;

/// <summary>
/// Set Influence (DialogueSystem.md 3.2): puts an actor's influence at a value, or raises it to at least or lowers it to
/// at most a value, for story events ("Rusk -40, not below 5" is a Change then an At least 5). Never shows a note.
/// </summary>
public partial class SetInfluenceAction : PageAction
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

    public InfluenceSetMode Mode
    {
        get;
        set => SetField(ref field, value);
    }

    public int Value
    {
        get;
        set => SetField(ref field, value);
    }

    public override string ToString() => $"Set Influence: {ActorName ?? "(no actor)"} " + Mode switch
    {
        InfluenceSetMode.AtLeast => $"at least {Value}",
        InfluenceSetMode.AtMost => $"at most {Value}",
        _ => $"= {Value}"
    };
}
