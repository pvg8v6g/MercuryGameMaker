using System.Collections.ObjectModel;
using GameLibrary.Commands;
using GameLibrary.Models;
using GameLibrary.Services.Json;
using GameLibrary.Utilities.Calculations;
using GameLibrary.Utilities.ComponentModels;
using MercuryLibrary.WinUI3Components;

namespace GameMaker.UX.ViewModels;

public abstract class BaseViewModel<T>(IJsonService jsonService) : PropertyChangedUpdater where T : BaseModel, new()
{
    #region Properties

    public T? CopiedModel
    {
        get;
        private set => SetField(ref field, value);
    }

    public int SelectedIndex
    {
        get;
        set
        {
            if (field == value) return;
            SetField(ref field, value);
            _ = OnSelectedIndexChanged(value);
            OnPropertyChanged(nameof(SelectedEntity));
        }
    } = -1;

    public T? SelectedEntity => SelectedIndex < 0 || SelectedIndex >= EntityCollection.Count || EntityCollection.Count < 1
        ? null
        : EntityCollection[SelectedIndex];

    protected abstract ObservableCollection<T> EntityCollection { get; }

    protected IJsonService JsonService => jsonService;

    #endregion

    #region Abstractions

    protected virtual Task OnSelectedIndexChanged(int index)
    {
        return Task.CompletedTask;
    }

    #endregion

    #region Relays

    public RelayCommand<string?> NewEntityCommand => new(NewEntity);

    public RelayCommand CopyEntityCommand => new(CopyEntity);

    public RelayCommand PasteEntityCommand => new(PasteEntity);

    public RelayCommand DeleteEntityCommand => new(DeleteEntity);

    #endregion

    #region Actions

    public AsyncRelayCommand LoadedCommand => new(Shown);

    protected virtual Task LoadedAction()
    {
        return Task.CompletedTask;
    }

    // pages are built once and kept (NavigationCacheMode), so showing one again re-reads every binding: whatever was
    // changed on another page in the meantime shows here, as it did when the page was built anew for each visit
    private async Task Shown()
    {
        await LoadedAction();
        if (_shownBefore) OnPropertyChanged(string.Empty);
        _shownBefore = true;
    }

    private bool _shownBefore;

    protected virtual void NewEntity(string? newEntityName = null)
    {
        newEntityName ??= $"New {typeof(T).Name}";
        var newObject = new T
        {
            Id = Calculations.GetNextId([.. EntityCollection.Select(x => x.Id)]),
            Name = newEntityName
        };

        var index = EntityCollection.AddSorted(newObject, x => x.Id);
        SelectedIndex = index;
    }

    protected virtual void CopyEntity()
    {
        CopiedModel = EntityCollection[SelectedIndex];
    }

    protected virtual void PasteEntity()
    {
        var clone = JsonService.Clone(CopiedModel!);
        if (clone is null) return;

        clone.Guid = Guid.NewGuid();
        clone.Id = Calculations.GetNextId([.. EntityCollection.Select(x => x.Id)]);

        var index = EntityCollection.AddSorted(clone, x => x.Id);
        SelectedIndex = index;
    }

    protected virtual void DeleteEntity()
    {
        var index = SelectedIndex;
        if (index < 0 || index >= EntityCollection.Count) return;

        EntityCollection.RemoveAt(index);

        if (EntityCollection.Count == 0)
        {
            SelectedIndex = -1;
        }
        else if (index >= EntityCollection.Count)
        {
            SelectedIndex = EntityCollection.Count - 1;
        }
        else
        {
            SelectedIndex = index;
            // Notify SelectedEntity since the object at this index has changed
            OnPropertyChanged(nameof(SelectedEntity));
        }
    }

    #endregion
}

public abstract class BaseViewModel : PropertyChangedUpdater
{
    #region Relays

    public AsyncRelayCommand LoadedCommand => new(Shown);

    #endregion

    #region Actions

    protected virtual Task LoadedAction()
    {
        return Task.CompletedTask;
    }

    // see BaseViewModel<T>.Shown: a kept page re-reads its bindings when it's shown again
    private async Task Shown()
    {
        await LoadedAction();
        if (_shownBefore) OnPropertyChanged(string.Empty);
        _shownBefore = true;
    }

    private bool _shownBefore;

    #endregion
}
