using System.Collections.Specialized;
using System.ComponentModel;
using GameMaker.UX.ViewModels.Rows;

namespace GameMaker.UX.ViewModels.Fields;

/// <summary>
/// A tick list of records (states, elements ...) the picked record holds, with a line naming what's ticked so nobody
/// has to scroll the list to see it. It takes the whole width of its group.
/// </summary>
public abstract class ListField(string label, string? tooltip) : EditorField(label, tooltip)
{
    public override bool IsWide => true;

    // the rows, for the template's list
    public abstract object Rows { get; }

    public string Picked
    {
        get;
        private set => SetField(ref field, value);
    } = string.Empty;

    protected void RefreshPicked(IEnumerable<RecordRow> rows)
    {
        var names = rows.Select(Picks).OfType<string>().ToArray();
        Picked = names.Length == 0 ? NothingPicked : string.Join(", ", names);
    }

    protected virtual string NothingPicked => "Nothing ticked yet.";

    // how a row reads in the "what's set" line, null when it isn't
    private static string? Picks(RecordRow row) => row switch
    {
        ToggleRow { IsChecked: true } => row.Name,
        ChanceRow { IsChecked: true } => row.Name,
        AmountRow { HasValue: true } amount => amount.Shown,
        _ => null
    };
}

/// <summary>
/// A list of plain tick boxes. What the toggle list template binds to.
/// </summary>
public abstract class ToggleListField(string label, string? tooltip) : ListField(label, tooltip);

/// <summary>
/// A list of tick boxes that each take a percent chance once ticked (the states an arte adds). What the chance list
/// template binds to.
/// </summary>
public abstract class ChanceListField(string label, string? tooltip) : ListField(label, tooltip);

/// <summary>
/// A list of number boxes, one per record (a state's attribute changes, an element's rates). What the amount list
/// template binds to; <see cref="HasPercent"/> shows the second, percent, column.
/// </summary>
public abstract class AmountListField(string label, string? tooltip) : ListField(label, tooltip)
{
    public abstract bool HasPercent { get; }

    public abstract string AmountHeader { get; }

    protected override string NothingPicked => "Nothing changed yet.";
}

/// <summary>
/// Follows the rows of a <see cref="RecordRows{TTarget,TRow}"/>: points them at the picked record and reports every
/// tick (the record's lists don't announce changes themselves).
/// </summary>
internal sealed class RowFollower<T, TRow>(RecordRows<T, TRow> rows, Func<T, bool>? when, Action edited, Action refreshPicked)
    where T : class
    where TRow : RecordRow, IBindsTo<T>
{
    private readonly HashSet<TRow> _followed = new(ReferenceEqualityComparer.Instance);

    private T? _target;

    private bool _subscribed;

    public RecordRows<T, TRow> Rows => rows;

    public bool IsShown => _target is not null && (when?.Invoke(_target) ?? true);

    public void Bind(T? target)
    {
        _target = target;
        if (!_subscribed) rows.CollectionChanged += OnRowsChanged;
        _subscribed = true;
        rows.Bind(target);
        Follow();
        refreshPicked();
    }

    // a reset list (a template cleared it) shows its ticks again
    public void Refresh()
    {
        rows.Bind(_target);
        refreshPicked();
    }

    private void OnRowsChanged(object? sender, NotifyCollectionChangedEventArgs e) => Follow();

    private void Follow()
    {
        foreach (var row in rows)
        {
            if (_followed.Add(row)) row.PropertyChanged += OnRowChanged;
        }
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not ("IsChecked" or "Chance" or "Amount" or "Percent")) return;

        refreshPicked();
        edited();
    }
}

public sealed class ToggleListField<T> : ToggleListField, ITargetedField<T> where T : class
{
    private readonly RowFollower<T, ToggleRow<T>> _follower;

    public ToggleListField(string label, string? tooltip, RecordRows<T, ToggleRow<T>> rows, Func<T, bool>? when) : base(label, tooltip)
    {
        _follower = new RowFollower<T, ToggleRow<T>>(rows, when, OnEdited, () => RefreshPicked(rows));
    }

    public override object Rows => _follower.Rows;

    internal override bool IsShown => _follower.IsShown;

    public void Bind(T? target) => _follower.Bind(target);

    internal override void Refresh() => _follower.Refresh();
}

public sealed class ChanceListField<T> : ChanceListField, ITargetedField<T> where T : class
{
    private readonly RowFollower<T, ChanceRow<T>> _follower;

    public ChanceListField(string label, string? tooltip, RecordRows<T, ChanceRow<T>> rows, Func<T, bool>? when) : base(label, tooltip)
    {
        _follower = new RowFollower<T, ChanceRow<T>>(rows, when, OnEdited, () => RefreshPicked(rows));
    }

    public override object Rows => _follower.Rows;

    internal override bool IsShown => _follower.IsShown;

    public void Bind(T? target) => _follower.Bind(target);

    internal override void Refresh() => _follower.Refresh();
}

public sealed class AmountListField<T> : AmountListField, ITargetedField<T> where T : class
{
    private readonly RowFollower<T, AmountRow<T>> _follower;

    public AmountListField(string label, string? tooltip, RecordRows<T, AmountRow<T>> rows, string amountHeader, bool hasPercent, Func<T, bool>? when) : base(label, tooltip)
    {
        _follower = new RowFollower<T, AmountRow<T>>(rows, when, OnEdited, () => RefreshPicked(rows));
        AmountHeader = amountHeader;
        HasPercent = hasPercent;
    }

    public override object Rows => _follower.Rows;

    public override bool HasPercent { get; }

    public override string AmountHeader { get; }

    internal override bool IsShown => _follower.IsShown;

    public void Bind(T? target) => _follower.Bind(target);

    internal override void Refresh() => _follower.Refresh();
}
