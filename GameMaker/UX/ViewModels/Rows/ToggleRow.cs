using GameLibrary.Models;

namespace GameMaker.UX.ViewModels.Rows;

/// <summary>
/// A tick box for a record: ticked when the picked record's list holds this record's Guid. What templates bind to.
/// </summary>
public abstract class ToggleRow(BaseModel record) : RecordRow(record)
{
    public abstract bool IsChecked { get; set; }
}

/// <summary>
/// A tick box for a record in one list of the picked <typeparamref name="TTarget"/>, such as an arte's Remove States
/// (<c>new ToggleRow&lt;Arte&gt;(state, x =&gt; x.RemoveStates)</c>).
/// </summary>
public sealed class ToggleRow<TTarget>(BaseModel record, Func<TTarget, ICollection<Guid>> list) : ToggleRow(record), IBindsTo<TTarget>
    where TTarget : class
{
    private TTarget? _target;

    // what the box last showed, so pointing every row at a new record only touches the boxes that change
    private bool _shown;

    public override bool IsChecked
    {
        get => _target is not null && list(_target).Contains(Record.Guid);
        set
        {
            if (_target is null || value == IsChecked) return;

            if (value) list(_target).Add(Record.Guid);
            else list(_target).Remove(Record.Guid);
            Refresh();
        }
    }

    public void Bind(TTarget? target)
    {
        _target = target;
        Refresh();
    }

    private void Refresh()
    {
        var isChecked = IsChecked;
        if (isChecked == _shown) return;

        _shown = isChecked;
        OnPropertyChanged(nameof(IsChecked));
    }
}
