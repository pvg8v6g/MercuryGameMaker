using System.Collections.ObjectModel;
using GameLibrary.Commands;
using GameMaker.UX.ViewModels.Rows;
using MercuryLibrary.WinUI3Components;

namespace GameMaker.UX.ViewModels.Fields;

/// <summary>
/// A card of fields that belong together ("Knock Back", "Add States"). A fixed group is always there; an effect group
/// (<see cref="CanRemove"/>) is a building block the record has only while it uses it: adding one gives it starting
/// values, removing it puts its fields back to "off". Only the fields that mean something for the record as it is now
/// are shown. What the group card template binds to.
/// </summary>
public abstract class FieldGroup(string key, string title, string description, string glyph) : PropertyChangedUpdater
{
    public string Key => key;

    public string Title => title;

    // what it does, in a line: under the title, and in the Add Effect list
    public string Description => description;

    // a Segoe Fluent Icons glyph
    public string Glyph => glyph;

    public abstract bool CanRemove { get; }

    // the small fields shown now, in the card's grid
    public ObservableCollection<EditorField> Fields { get; } = [];

    // the lists shown now, full width under the grid
    public ObservableCollection<EditorField> Lists { get; } = [];

    public bool HasFields
    {
        get;
        protected set => SetField(ref field, value);
    }

    public abstract RelayCommand AddCommand { get; }

    public abstract RelayCommand RemoveCommand { get; }
}

/// <summary>
/// A <see cref="FieldGroup"/> of the picked <typeparamref name="T"/>, described with the builder methods:
/// <code>
/// new FieldGroup&lt;Arte&gt;("knockBack", "Knock Back", "Pushes every fighter it lands on away.", "")
///     .Whole("Tiles", null, x =&gt; x.KnockBack, (x, v) =&gt; x.KnockBack = v, min: 1)
///     .Effect(used: x =&gt; x.KnockBack &gt; 0, add: x =&gt; x.KnockBack = 1, reset: x =&gt; x.KnockBack = 0);
/// </code>
/// </summary>
public sealed class FieldGroup<T>(string key, string title, string description, string glyph) : FieldGroup(key, title, description, glyph)
    where T : class
{
    #region Fields

    private readonly List<EditorField> _all = [];

    private Func<T, bool>? _used;
    private Action<T>? _add;
    private Action<T>? _reset;

    private T? _target;

    #endregion

    #region Properties

    public override bool CanRemove => _used is not null;

    public override RelayCommand AddCommand => new(() => Added?.Invoke(this));

    public override RelayCommand RemoveCommand => new(() => Removed?.Invoke(this));

    // the owner (FieldGroups) opens and closes effect groups
    internal event Action<FieldGroup<T>>? Added;

    internal event Action<FieldGroup<T>>? Removed;

    internal event Action? Edited;

    #endregion

    #region Builder

    /// <summary>
    /// Makes the group a building block: there while <paramref name="used"/> holds, <paramref name="add"/> gives it
    /// starting values, <paramref name="reset"/> turns it off again.
    /// </summary>
    public FieldGroup<T> Effect(Func<T, bool> used, Action<T> add, Action<T> reset)
    {
        _used = used;
        _add = add;
        _reset = reset;
        return this;
    }

    public FieldGroup<T> Number(string label, string? tooltip, Func<T, double> get, Action<T, double> set, double min = double.MinValue, double max = double.MaxValue, double step = 0.1, Func<T, bool>? when = null)
    {
        return Add(new NumberField<T>(label, tooltip, get, set, false, when) { Minimum = min, Maximum = max, SmallChange = step, LargeChange = step * 10 });
    }

    public FieldGroup<T> Whole(string label, string? tooltip, Func<T, int> get, Action<T, int> set, int min = int.MinValue, int max = int.MaxValue, int step = 1, Func<T, bool>? when = null)
    {
        return Add(new NumberField<T>(label, tooltip, x => get(x), (x, v) => set(x, (int) v), true, when) { Minimum = min, Maximum = max, SmallChange = step, LargeChange = step * 10 });
    }

    /// <summary>
    /// A time kept in updates (60 = 1 second), edited in seconds.
    /// </summary>
    public FieldGroup<T> Seconds(string label, string? tooltip, Func<T, int> get, Action<T, int> set, double min = 0, Func<T, bool>? when = null)
    {
        return Add(new NumberField<T>(label, tooltip, x => Math.Round(get(x) / 60.0, 2), (x, v) => set(x, (int) Math.Round(v * 60)), false, when)
        {
            Minimum = min,
            SmallChange = 0.1,
            LargeChange = 1
        });
    }

    public FieldGroup<T> Toggle(string label, string? tooltip, Func<T, bool> get, Action<T, bool> set, Func<T, bool>? when = null)
    {
        return Add(new ToggleField<T>(label, tooltip, get, set, when));
    }

    public FieldGroup<T> Choice<TValue>(string label, string? tooltip, Func<T, TValue> get, Action<T, TValue> set, IEnumerable<(TValue value, string name, string? hint)> options, Func<T, bool>? when = null)
        where TValue : struct, Enum
    {
        ChoiceOption[] choices = [.. options.Select(x => new ChoiceOption(x.name, x.hint, x.value))];
        return Add(new ChoiceField<T, TValue>(label, tooltip, choices, get, set, when));
    }

    public FieldGroup<T> Toggles(string label, string? tooltip, RecordRows<T, ToggleRow<T>> rows, Func<T, bool>? when = null)
    {
        return Add(new ToggleListField<T>(label, tooltip, rows, when));
    }

    public FieldGroup<T> Chances(string label, string? tooltip, RecordRows<T, ChanceRow<T>> rows, Func<T, bool>? when = null)
    {
        return Add(new ChanceListField<T>(label, tooltip, rows, when));
    }

    public FieldGroup<T> Picker(string label, string? tooltip, object items, Func<T, Guid?> get, Action<T, Guid?> set, bool showIcons = false, Func<T, bool>? when = null)
    {
        return Add(new PickerField<T>(label, tooltip, items, showIcons, get, set, when));
    }

    /// <summary>
    /// A number box per record; with <paramref name="hasPercent"/> a second box per record, in percent.
    /// </summary>
    public FieldGroup<T> Amounts(string label, string? tooltip, RecordRows<T, AmountRow<T>> rows, string amountHeader, bool hasPercent = false, Func<T, bool>? when = null)
    {
        return Add(new AmountListField<T>(label, tooltip, rows, amountHeader, hasPercent, when));
    }

    private FieldGroup<T> Add(EditorField field)
    {
        _all.Add(field);
        field.Edited += () => Edited?.Invoke();
        return this;
    }

    #endregion

    #region Functions

    // whether the record uses this block now (a fixed group always shows)
    internal bool IsUsed(T target) => _used?.Invoke(target) ?? true;

    internal void ApplyStart(T target) => _add?.Invoke(target);

    internal void Reset(T target) => _reset?.Invoke(target);

    internal void Bind(T? target)
    {
        _target = target;
        foreach (var field in _all) ((ITargetedField<T>) field).Bind(target);
        SyncShown();
    }

    internal void Refresh()
    {
        foreach (var field in _all) field.Refresh();
        SyncShown();
    }

    private void SyncShown()
    {
        EditorField[] shown = _target is null ? [] : [.. _all.Where(x => x.IsShown)];
        Fields.SyncTo([.. shown.Where(x => !x.IsWide)]);
        Lists.SyncTo([.. shown.Where(x => x.IsWide)]);
        HasFields = shown.Length > 0;
    }

    #endregion
}
