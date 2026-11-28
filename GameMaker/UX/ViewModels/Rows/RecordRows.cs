using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using GameLibrary.Models;

namespace GameMaker.UX.ViewModels.Rows;

/// <summary>
/// The rows of a list made from a game collection (every state, every arte ...), for editing the record a page has
/// picked. Each record gets one row, made the first time the list is used and kept after that. Picking another record
/// only points the rows there (<see cref="Bind"/>), and adding, deleting or reordering records only adds, removes or
/// moves their own rows, so the list on screen is never torn down and built again.
/// </summary>
/// <remarks>
/// With <c>leaveOutTarget</c> the picked record's own row isn't in the list, for lists like "the artes a random arte
/// can draw" that must never hold the record itself.
/// </remarks>
public sealed class RecordRows<TTarget, TRow> : ObservableCollection<TRow>
    where TTarget : class
    where TRow : RecordRow, IBindsTo<TTarget>
{
    #region Fields

    private readonly IReadOnlyList<BaseModel> _source;
    private readonly Func<BaseModel, TRow> _create;
    private readonly bool _leaveOutTarget;

    // the row of every record that has one, by the record itself (records are equal by Guid, and a pasted copy
    // briefly shares its original's)
    private readonly Dictionary<BaseModel, TRow> _rows = new(ReferenceEqualityComparer.Instance);

    private TTarget? _target;

    // nothing is made until a page first uses the list
    private bool _used;

    #endregion

    #region Constructor

    public RecordRows(IReadOnlyList<BaseModel> source, Func<BaseModel, TRow> create, bool leaveOutTarget = false)
    {
        _source = source;
        _create = create;
        _leaveOutTarget = leaveOutTarget;

        if (source is INotifyCollectionChanged changes) changes.CollectionChanged += OnSourceChanged;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Points every row at the picked record, null for none.
    /// </summary>
    public void Bind(TTarget? target)
    {
        _target = target;
        _used = true;
        Sync();
        foreach (var row in this) row.Bind(target);
    }

    /// <summary>
    /// Stops following the collection and its records, for a list that lives shorter than the game's data (a popup's).
    /// A page's lists live as long as the page and never need this.
    /// </summary>
    public void Release()
    {
        if (_source is INotifyCollectionChanged changes) changes.CollectionChanged -= OnSourceChanged;
        foreach (var row in _rows.Values) row.Unwatch();
        _rows.Clear();
        _used = false;
    }

    #endregion

    #region Private Methods

    private void OnSourceChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_used) Sync();
    }

    // brings the list in line with the collection, touching only the rows that have to change
    private void Sync()
    {
        var wanted = new List<TRow>(_source.Count);
        var present = new HashSet<BaseModel>(ReferenceEqualityComparer.Instance);
        foreach (var record in _source)
        {
            present.Add(record);
            if (_leaveOutTarget && ReferenceEquals(record, _target)) continue;

            if (!_rows.TryGetValue(record, out var row))
            {
                row = _create(record);
                row.Watch();
                row.Bind(_target);
                _rows[record] = row;
            }

            wanted.Add(row);
        }

        // a deleted record's row goes for good
        foreach (var gone in _rows.Keys.Where(x => !present.Contains(x)).ToArray())
        {
            _rows[gone].Unwatch();
            _rows.Remove(gone);
        }

        // the first fill goes in as one change, not one per row
        if (Count == 0)
        {
            if (wanted.Count == 0) return;

            foreach (var row in wanted) Items.Add(row);
            OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
            OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
            OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
            return;
        }

        // rows that no longer belong come out first, so the ones after them don't all have to move up one by one
        var keep = new HashSet<TRow>(wanted, ReferenceEqualityComparer.Instance);
        for (var i = Count - 1; i >= 0; i--)
        {
            if (!keep.Contains(this[i])) RemoveAt(i);
        }

        for (var i = 0; i < wanted.Count; i++)
        {
            if (i < Count && ReferenceEquals(this[i], wanted[i])) continue;

            var at = IndexOf(wanted[i]);
            if (at >= 0) Move(at, i);
            else Insert(i, wanted[i]);
        }
    }

    #endregion
}
