namespace GameMaker.UX.ViewModels.Fields;

/// <summary>
/// One record picked from a game collection (an arte, an animation ...), kept by its Guid, or none. What the picker
/// template binds to: a searchable EnginePicker.
/// </summary>
public abstract class PickerField(string label, string? tooltip, object items, bool showIcons) : EditorField(label, tooltip)
{
    public object Items => items;

    public bool ShowIcons => showIcons;

    public abstract Guid? Value { get; set; }
}

/// <summary>
/// A <see cref="PickerField"/> of the picked <typeparamref name="T"/>.
/// </summary>
public sealed class PickerField<T>(string label, string? tooltip, object items, bool showIcons, Func<T, Guid?> get, Action<T, Guid?> set, Func<T, bool>? when)
    : PickerField(label, tooltip, items, showIcons), ITargetedField<T>
    where T : class
{
    private T? _target;

    private Guid? _shown;

    public override Guid? Value
    {
        get => _target is null ? null : get(_target);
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
