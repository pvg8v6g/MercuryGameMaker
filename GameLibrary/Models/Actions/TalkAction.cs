namespace GameLibrary.Models.Actions;

/// <summary>
/// Talk (DialogueSystem.md 6): asks the talk board what a character has to say and plays it: their best ready talk,
/// else the refusal of one they won't have yet, else their idle talk. Put on a party member standing on a map (at camp)
/// so walking up to them talks to them; the talk menu uses it too. That person shows a speech balloon while they have
/// something new.
/// </summary>
public partial class TalkAction : PageAction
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

    public override string ToString() => $"Talk: {ActorName ?? "(no actor)"}";
}
