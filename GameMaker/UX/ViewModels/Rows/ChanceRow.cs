using GameLibrary.Models;

namespace GameMaker.UX.ViewModels.Rows;

/// <summary>
/// One row of the states an arte or a consumable adds: whether it adds the state, and the percent chance of it going
/// on. What templates bind to.
/// </summary>
public abstract class ChanceRow(BaseModel record) : RecordRow(record)
{
    public abstract bool IsChecked { get; set; }

    public abstract string Chance { get; set; }
}

/// <summary>
/// A <see cref="ChanceRow"/> for the picked <typeparamref name="TTarget"/>: the list of states it adds and the chances
/// of the ones that don't always go on.
/// </summary>
public sealed class ChanceRow<TTarget>(BaseModel record, Func<TTarget, ICollection<Guid>> adds, Func<TTarget, Dictionary<Guid, int>> chances)
    : ChanceRow(record), IBindsTo<TTarget>
    where TTarget : class
{
    #region Constants

    private const int Always = 100;

    #endregion

    #region Fields

    private TTarget? _target;

    // what the row last showed, so pointing every row at a new record only touches the rows that change
    private (bool isChecked, string chance) _shown = (false, Always.ToString());

    #endregion

    #region Properties

    public override bool IsChecked
    {
        get => _target is not null && adds(_target).Contains(Record.Guid);
        set
        {
            if (_target is null || value == IsChecked) return;

            if (value)
            {
                adds(_target).Add(Record.Guid);
            }
            else
            {
                adds(_target).Remove(Record.Guid);
                chances(_target).Remove(Record.Guid);
            }

            Refresh();
        }
    }

    // only a chance under 100 is kept. An emptied box changes nothing, so a new number can be typed
    public override string Chance
    {
        get => (_target is null ? Always : chances(_target).GetValueOrDefault(Record.Guid, Always)).ToString();
        set
        {
            if (_target is null || !IsChecked || !int.TryParse(value, out var result)) return;

            result = Math.Clamp(result, 0, Always);
            if (result == Always) chances(_target).Remove(Record.Guid);
            else chances(_target)[Record.Guid] = result;

            Refresh();
        }
    }

    #endregion

    #region Functions

    public void Bind(TTarget? target)
    {
        _target = target;
        Refresh();
    }

    private void Refresh()
    {
        var (isChecked, chance) = (IsChecked, Chance);
        if (isChecked != _shown.isChecked) OnPropertyChanged(nameof(IsChecked));
        if (chance != _shown.chance) OnPropertyChanged(nameof(Chance));
        _shown = (isChecked, chance);
    }

    #endregion
}
