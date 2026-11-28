namespace GameMaker.UX.ViewModels.Fields;

/// <summary>
/// A number: a whole number, a decimal, or a time in seconds kept as updates (60 = 1 second). What the number template
/// binds to.
/// </summary>
public abstract class NumberField(string label, string? tooltip) : EditorField(label, tooltip)
{
    public abstract double Value { get; set; }

    public double Minimum { get; init; } = double.MinValue;

    public double Maximum { get; init; } = double.MaxValue;

    public double SmallChange { get; init; } = 1;

    public double LargeChange { get; init; } = 10;
}

/// <summary>
/// A <see cref="NumberField"/> of the picked <typeparamref name="T"/>. A cleared box (NaN) is ignored and shows the
/// value again; a whole-number field rounds what's typed.
/// </summary>
public sealed class NumberField<T>(string label, string? tooltip, Func<T, double> get, Action<T, double> set, bool wholeNumbers, Func<T, bool>? when)
    : NumberField(label, tooltip), ITargetedField<T>
    where T : class
{
    private T? _target;

    // what the box last showed, so a refresh only touches boxes whose number changed (and never fights the one being typed in)
    private double _shown = double.NaN;

    public override double Value
    {
        get => _target is null ? 0 : get(_target);
        set
        {
            if (_target is null) return;
            if (double.IsNaN(value))
            {
                _shown = double.NaN;
                Refresh();
                return;
            }

            var number = Math.Clamp(wholeNumbers ? Math.Round(value) : value, Minimum, Maximum);
            if (number.Equals(get(_target))) return;

            set(_target, number);
            _shown = get(_target);
            OnEdited();
            if (!_shown.Equals(value)) OnPropertyChanged(nameof(Value));
        }
    }

    internal override bool IsShown => _target is not null && (when?.Invoke(_target) ?? true);

    public void Bind(T? target)
    {
        _target = target;
        Refresh();
    }

    internal override void Refresh()
    {
        var value = Value;
        if (value.Equals(_shown)) return;

        _shown = value;
        OnPropertyChanged(nameof(Value));
    }
}
