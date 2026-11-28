namespace GameMaker.UX.ViewModels.Fields;

/// <summary>
/// One option of a <see cref="ChoiceField"/>: the name it's shown by, a line saying what it does, and its value.
/// </summary>
public sealed record ChoiceOption(string Name, string? Hint, object Value);

/// <summary>
/// One of a fixed set of options (an enum, shown by friendly names). The line under the box says what the picked
/// option does, so the choice reads without a tooltip. What the choice template binds to.
/// </summary>
public abstract class ChoiceField(string label, string? tooltip, IReadOnlyList<ChoiceOption> options) : EditorField(label, tooltip)
{
    public IReadOnlyList<ChoiceOption> Options => options;

    public abstract ChoiceOption? Selected { get; set; }

    public string? SelectedHint => Selected?.Hint;

    public bool HasHint => !string.IsNullOrEmpty(SelectedHint);
}

/// <summary>
/// A <see cref="ChoiceField"/> of the picked <typeparamref name="T"/>, for an enum <typeparamref name="TValue"/>. Values
/// left out of the options can't be picked (a block that's only there while it isn't None leaves None out).
/// </summary>
public sealed class ChoiceField<T, TValue>(string label, string? tooltip, IReadOnlyList<ChoiceOption> options, Func<T, TValue> get, Action<T, TValue> set, Func<T, bool>? when)
    : ChoiceField(label, tooltip, options), ITargetedField<T>
    where T : class
    where TValue : struct, Enum
{
    private T? _target;

    private ChoiceOption? _shown;

    public override ChoiceOption? Selected
    {
        get => _target is null ? null : Options.FirstOrDefault(x => x.Value.Equals(get(_target)));

        // switching options passes through "nothing picked" (null), which is ignored so the value stays until the new
        // one is picked
        set
        {
            if (_target is null || value?.Value is not TValue picked || picked.Equals(get(_target))) return;

            set(_target, picked);
            _shown = value;
            OnEdited();
            OnPropertyChanged(nameof(SelectedHint));
            OnPropertyChanged(nameof(HasHint));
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
        var selected = Selected;
        if (ReferenceEquals(selected, _shown)) return;

        _shown = selected;
        OnPropertyChanged(nameof(Selected));
        OnPropertyChanged(nameof(SelectedHint));
        OnPropertyChanged(nameof(HasHint));
    }
}
