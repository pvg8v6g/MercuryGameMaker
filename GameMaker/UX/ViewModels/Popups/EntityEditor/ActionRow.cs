using System.Collections.ObjectModel;
using GameLibrary.Behaviors;
using GameLibrary.Enumerations;
using GameLibrary.Models.Actions;
using GameLibrary.Utilities;
using GameMaker.UX.ViewModels.ActionLists;
using MercuryLibrary.WinUI3Components;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace GameMaker.UX.ViewModels.Popups.EntityEditor;

public enum ActionRowKind
{
    Normal,
    Else,
    Case,
    Otherwise,
    End,
    Blank
}

/// <summary>
/// A single flattened row in the page actions list. Real actions are <see cref="ActionRowKind.Normal"/> rows. An If or
/// a Switch also makes marker rows (Else, Case, Otherwise, End) and a <see cref="ActionRowKind.Blank"/> "add here" row
/// at the end of each of its sections; those are presentation-only.
/// </summary>
public class ActionRow : PropertyChangedUpdater, IContextMenuSuppressible
{
    public PageAction? Action { get; init; }

    public ActionRowKind Kind { get; init; } = ActionRowKind.Normal;

    public int Indent { get; init; }

    /// <summary>The If or Switch this row belongs to, or null for the top-level page action list.</summary>
    public PageAction? Parent { get; init; }

    /// <summary>
    /// The list the row is in: for an action or blank row the list holding it, for an Else, Case or Otherwise marker the
    /// section the marker starts, and for an End marker the list holding the If or Switch it ends. Null is the page's
    /// own list.
    /// </summary>
    public ObservableCollection<PageAction>? List { get; init; }

    /// <summary>For a marker row, the section just above it (where a row dropped above the marker goes), if any.</summary>
    public ObservableCollection<PageAction>? PreviousList { get; init; }

    /// <summary>The case a Case marker starts.</summary>
    public SwitchCase? Case { get; init; }

    /// <summary>A Case marker's text when it isn't a Switch's case, such as a Random Line's "Line 2 · when ...".</summary>
    public string? Label { get; init; }

    public Thickness IndentMargin => new(Indent * 24, 0, 0, 0);

    /// <summary>
    /// Category accent brush for the row's action, matching the colour-coded "Add" menu groups. Markers use the Flow
    /// colour (they are branch-flow structure); blank rows fall back to the default text brush.
    /// </summary>
    public Brush Foreground =>
        (Kind == ActionRowKind.Normal && Action is not null
            ? ActionListEditor.ColorForAction(Action)?.ToDarkenedBrush()
            : IsMarker
                ? ActionColor.Flow.ToDarkenedBrush()
                : null)
        ?? (Brush)Application.Current.Resources["TextFillColorPrimaryBrush"];

    public bool IsMarker => Kind is ActionRowKind.Else or ActionRowKind.Case or ActionRowKind.Otherwise or ActionRowKind.End;

    /// <summary>Marker rows ignore context-menu and double-click interactions.</summary>
    public bool SuppressContextMenu => IsMarker;

    public string DisplayText => Kind switch
    {
        ActionRowKind.Else => "Else",
        ActionRowKind.Case => Label ?? Case?.ToString() ?? "Case",
        ActionRowKind.Otherwise => "Otherwise",
        ActionRowKind.End => "End",
        ActionRowKind.Blank => "◇",
        _ => Action?.ToString() ?? string.Empty
    };
}
