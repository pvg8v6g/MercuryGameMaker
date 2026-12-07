using System.Collections.ObjectModel;

namespace GameLibrary.Models.Actions;

/// <summary>
/// Random Line (DialogueSystem.md 3.2): plays one of its lines, picked at random from those whose condition passes. For
/// idle chatter, so a party member doesn't say the same thing every time. Each line holds its own actions, usually one
/// Dialogue block, and shows in the page list like a Switch's cases. The same line isn't picked twice in a row while
/// another one can be.
/// </summary>
public partial class RandomLineAction : PageAction
{
    public ObservableCollection<RandomLine> Lines { get; init; } = [];

    public override string ToString() => Lines.Count == 1 ? "Random Line (1 line)" : $"Random Line ({Lines.Count} lines)";
}
