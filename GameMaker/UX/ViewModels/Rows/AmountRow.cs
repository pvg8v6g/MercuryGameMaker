using GameLibrary.Models;

namespace GameMaker.UX.ViewModels.Rows;

/// <summary>
/// One row of the amounts a record keeps by another record: "Defense -20 and -10%" on a state, "Fire 50%" on a piece of
/// armour. An empty box (or the no-change number) leaves the record out. What templates bind to.
/// </summary>
public abstract class AmountRow(BaseModel record) : RecordRow(record)
{
    public abstract string Amount { get; set; }

    // a second number beside the first, in percent (a state's attribute changes have a flat and a percent change)
    public abstract string Percent { get; set; }

    public abstract bool HasPercent { get; }

    // whether either number changes anything, for the list's "what's set" line
    public abstract bool HasValue { get; }

    // the row in a few words, for that line: "Defense -20, -10%"
    public abstract string Shown { get; }
}

/// <summary>
/// An <see cref="AmountRow"/> for the picked <typeparamref name="TTarget"/>: its <paramref name="amounts"/> by record,
/// <paramref name="none"/> meaning no change (0 for a flat change, 100 for a rate), and optionally its
/// <paramref name="percents"/> (0 is no change).
/// </summary>
public sealed class AmountRow<TTarget>(BaseModel record, Func<TTarget, Dictionary<Guid, int>> amounts, int none, Func<TTarget, Dictionary<Guid, int>>? percents = null, string unit = "")
    : AmountRow(record), IBindsTo<TTarget>
    where TTarget : class
{
    private TTarget? _target;

    private (string amount, string percent) _shown = (none.ToString(), "0");

    public override string Amount
    {
        get => (_target is null ? none : amounts(_target).GetValueOrDefault(Record.Guid, none)).ToString();
        set
        {
            if (_target is null) return;
            if (!Write(amounts(_target), value, none)) return;
            Refresh();
        }
    }

    public override string Percent
    {
        get => (_target is null || percents is null ? 0 : percents(_target).GetValueOrDefault(Record.Guid)).ToString();
        set
        {
            if (_target is null || percents is null) return;
            if (!Write(percents(_target), value, 0)) return;
            Refresh();
        }
    }

    public override bool HasPercent => percents is not null;

    public override bool HasValue => Amount != none.ToString() || Percent != "0";

    public override string Shown
    {
        get
        {
            var parts = new List<string>();
            if (Amount != none.ToString()) parts.Add(Signed(Amount, none == 0) + unit);
            if (Percent != "0") parts.Add(Signed(Percent, true) + "%");
            return $"{Name} {string.Join(", ", parts)}";
        }
    }

    public void Bind(TTarget? target)
    {
        _target = target;
        Refresh();
    }

    // an emptied box or the no-change number removes the record; anything else that isn't a number is ignored
    private bool Write(Dictionary<Guid, int> values, string text, int noChange)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            values.Remove(Record.Guid);
            return true;
        }

        if (!int.TryParse(text, out var number)) return false;

        if (number == noChange) values.Remove(Record.Guid);
        else values[Record.Guid] = number;
        return true;
    }

    private static string Signed(string number, bool signed) => signed && !number.StartsWith('-') ? "+" + number : number;

    private void Refresh()
    {
        var (amount, percent) = (Amount, Percent);
        if (amount != _shown.amount) OnPropertyChanged(nameof(Amount));
        if (percent != _shown.percent) OnPropertyChanged(nameof(Percent));
        _shown = (amount, percent);
    }
}
