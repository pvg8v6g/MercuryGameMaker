using System.Collections.ObjectModel;
using System.ComponentModel;
using MercuryLibrary.WinUI3Components;

namespace GameMaker.UX.ViewModels.Fields;

/// <summary>
/// The groups of one editor, as the effects editor (EffectsEditor) shows them: what the record has, and what it can add.
/// </summary>
public abstract class FieldGroups : PropertyChangedUpdater
{
    public ObservableCollection<FieldGroup> Shown { get; } = [];

    public ObservableCollection<FieldGroup> Available { get; } = [];

    // whether there's anything left to add, for the Add an Effect button
    public bool HasAvailable
    {
        get;
        protected set => SetField(ref field, value);
    }

    // the record has nothing but its fixed groups (a new one), for the template gallery
    public bool IsBare
    {
        get;
        protected set => SetField(ref field, value);
    }
}

/// <summary>
/// The groups of one editor, pointed at the record a page has picked. <see cref="Shown"/> is what the record has: its
/// fixed groups, then the effect groups it uses, always in the order they were described. <see cref="Available"/> is
/// what the Add Effect list offers. An effect that was just added shows even before any of its numbers are set (an
/// empty Add States), for as long as the editor runs; a saved record shows the effects it actually uses.
/// </summary>
public sealed class FieldGroups<T> : FieldGroups where T : class, INotifyPropertyChanged
{
    #region Fields

    private readonly IReadOnlyList<FieldGroup<T>> _all;

    // effects added to a record that don't show in its values yet, by record
    private readonly Dictionary<T, HashSet<string>> _opened = new(ReferenceEqualityComparer.Instance);

    private T? _target;

    #endregion

    #region Constructor

    public FieldGroups(params FieldGroup<T>[] groups)
    {
        _all = groups;
        foreach (var group in groups)
        {
            group.Added += Open;
            group.Removed += Close;
            group.Edited += OnEdited;
        }
    }

    #endregion

    #region Properties

    // anything about the record changed through these groups, or by itself (for summaries and warnings)
    public event Action? Changed;

    #endregion

    #region Functions

    public void Bind(T? target)
    {
        if (_target is not null) _target.PropertyChanged -= OnTargetChanged;
        _target = target;
        if (_target is not null) _target.PropertyChanged += OnTargetChanged;

        foreach (var group in _all) group.Bind(target);
        SyncShown();
    }

    // reads the record again: after something outside the groups changed it (a template)
    public void Refresh()
    {
        foreach (var group in _all) group.Refresh();
        SyncShown();
        Changed?.Invoke();
    }

    /// <summary>
    /// Turns every effect off, for a template to start from nothing.
    /// </summary>
    public void ResetAll(T target)
    {
        foreach (var group in _all.Where(x => x.CanRemove)) group.Reset(target);
        _opened.Remove(target);
    }

    /// <summary>
    /// Shows an effect on a record even before its values say it's used (a template's empty Add States).
    /// </summary>
    public void Open(T target, string key)
    {
        if (!_opened.TryGetValue(target, out var keys)) _opened[target] = keys = [];
        keys.Add(key);
    }

    #endregion

    #region Private Methods

    private void Open(FieldGroup<T> group)
    {
        if (_target is null) return;

        group.ApplyStart(_target);
        Open(_target, group.Key);
        Refresh();
    }

    private void Close(FieldGroup<T> group)
    {
        if (_target is null) return;

        group.Reset(_target);
        _opened.GetValueOrDefault(_target)?.Remove(group.Key);
        Refresh();
    }

    private void OnTargetChanged(object? sender, PropertyChangedEventArgs e) => Refresh();

    private void OnEdited()
    {
        SyncShown();
        Changed?.Invoke();
    }

    private bool IsShown(FieldGroup<T> group)
    {
        if (_target is null) return false;
        return group.IsUsed(_target) || _opened.GetValueOrDefault(_target)?.Contains(group.Key) == true;
    }

    private void SyncShown()
    {
        Shown.SyncTo([.. _all.Where(IsShown)]);
        Available.SyncTo([.. _all.Where(x => x.CanRemove && _target is not null && !IsShown(x))]);
        HasAvailable = Available.Count > 0;
        IsBare = _target is not null && Shown.All(x => !x.CanRemove);
    }

    #endregion
}
