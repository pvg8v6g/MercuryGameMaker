using System.Collections.ObjectModel;

namespace GameLibrary.Models.Actions;

/// <summary>Walks the action lists that actions hold inside them: an If's two sections, a Switch's cases and a Random Line's lines.</summary>
public static class PageActions
{
    /// <summary>The lists directly inside an action, in the order the page list shows them.</summary>
    public static IEnumerable<ObservableCollection<PageAction>> Lists(PageAction action)
    {
        switch (action)
        {
            case BranchAction branch:
                yield return branch.BranchActions;
                yield return branch.ElseActions;
                break;
            case SwitchAction @switch:
                foreach (var @case in @switch.Cases) yield return @case.Actions;
                yield return @switch.OtherwiseActions;
                break;
            case RandomLineAction random:
                foreach (var line in random.Lines) yield return line.Actions;
                break;
        }
    }

    /// <summary>Every action in the lists, and every action inside those, at any depth.</summary>
    public static IEnumerable<PageAction> All(IEnumerable<PageAction> actions)
    {
        foreach (var action in actions)
        {
            yield return action;
            foreach (var inner in Lists(action).SelectMany(All)) yield return inner;
        }
    }

    /// <summary>Every list inside an action, at any depth.</summary>
    public static IEnumerable<ObservableCollection<PageAction>> ListsWithin(PageAction action) =>
        Lists(action).SelectMany(list => list.SelectMany(ListsWithin).Prepend(list));
}
