using System.Collections.ObjectModel;
using MercuryLibrary.WinUI3Components;

namespace GameMaker.UX.ViewModels.Fields;

/// <summary>
/// One setting of a record, described once (its label, its tooltip, how to read and write it, when it means anything)
/// so the editor can be built from the description instead of by hand: the field templates (FieldTemplates.xaml) pick
/// a control for each kind of field. Fields live in a <see cref="FieldGroup"/>, which points them at the record a page
/// has picked.
/// </summary>
/// <remarks>
/// Not generic on purpose: a DataTemplate's x:DataType can't name a generic type, so the templates bind to the field
/// kinds below this, and the generic class under each knows how to read and write the record.
/// </remarks>
public abstract class EditorField(string label, string? tooltip) : PropertyChangedUpdater
{
    public string Label => label;

    public string? Tooltip => tooltip;

    // a field that takes the whole width of its group (a list) instead of a cell of the grid
    public virtual bool IsWide => false;

    // whether it means anything for the record as it is now (Hit Interval only once there's more than one hit)
    internal abstract bool IsShown { get; }

    // reads the record again and tells the control if anything changed
    internal abstract void Refresh();

    // the user changed the record through this field
    internal event Action? Edited;

    protected void OnEdited() => Edited?.Invoke();
}

/// <summary>
/// A field that can be pointed at the record a page has picked (null for none).
/// </summary>
internal interface ITargetedField<in T> where T : class
{
    void Bind(T? target);
}

internal static class FieldSync
{
    // brings a shown list in line with the wanted one, touching only what has to change, so the controls of fields that
    // stay are never rebuilt
    public static void SyncTo<TItem>(this ObservableCollection<TItem> shown, IReadOnlyList<TItem> wanted) where TItem : class
    {
        var keep = new HashSet<TItem>(wanted, ReferenceEqualityComparer.Instance);
        for (var i = shown.Count - 1; i >= 0; i--)
        {
            if (!keep.Contains(shown[i])) shown.RemoveAt(i);
        }

        for (var i = 0; i < wanted.Count; i++)
        {
            if (i < shown.Count && ReferenceEquals(shown[i], wanted[i])) continue;

            var at = shown.IndexOf(wanted[i]);
            if (at >= 0) shown.Move(at, i);
            else shown.Insert(i, wanted[i]);
        }
    }
}
