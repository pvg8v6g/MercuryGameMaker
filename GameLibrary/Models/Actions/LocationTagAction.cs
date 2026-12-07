namespace GameLibrary.Models.Actions;

/// <summary>
/// Location Tag (DialogueSystem.md 3.4): turns a location tag on or off wherever the player goes, until a page turns it
/// back, such as a "make camp" command that makes any spot a camp, or no_talk for a stretch of story. Saved with the game.
/// </summary>
public partial class LocationTagAction : PageAction
{
    public string? Tag
    {
        get;
        set => SetField(ref field, value);
    }

    // off takes the tag away again (only one a page added: a map's own tags stay)
    public bool Add
    {
        get;
        set => SetField(ref field, value);
    } = true;

    public override string ToString() => $"Location Tag: {(Add ? "add" : "remove")} {Tag}";
}
