namespace GameLibrary.Models.Actions;

/// <summary>
/// Refresh Talk Board (DialogueSystem.md 6): with one new talk at a time on, lets every character offer their next new
/// talk again. Put it on whatever counts as resting (an inn, a camp's bedroll).
/// </summary>
public partial class RefreshTalkBoardAction : PageAction
{
    public override string ToString() => "Refresh Talk Board";
}
