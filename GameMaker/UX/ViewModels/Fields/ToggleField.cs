namespace GameMaker.UX.ViewModels.Fields;

/// <summary>
/// An on/off setting. What the toggle template binds to.
/// </summary>
public abstract class ToggleField(string label, string? tooltip) : EditorField(label, tooltip)
{
    public abstract bool Value { get; set; }
}

/// <summary>
/// A <see cref="ToggleField"/> of the picked <typeparamref name="T"/>.
/// </summary>
public sealed class ToggleField<T>(string label, string? tooltip, Func<T, bool> get, Action<T, bool> set, Func<T, bool>? when)
    : ToggleField(label, tooltip), ITargetedField<T>
    where T : class
{
    private T? _target;

    private bool _shown;

    public override bool Value
    {
        get => _target is not null && get(_target);
        set
        {
            if (_target is null || value == get(_target)) return;

            set(_target, value);
            _shown = value;
            OnEdited();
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
        if (value == _shown) return;

        _shown = value;
        OnPropertyChanged(nameof(Value));
    }
}
