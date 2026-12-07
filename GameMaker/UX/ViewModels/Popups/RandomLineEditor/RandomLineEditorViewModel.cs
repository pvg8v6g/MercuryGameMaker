using System.Collections.ObjectModel;
using System.Text.Json;
using GameLibrary.Commands;
using GameLibrary.Models.Actions;
using GameLibrary.Models.Conditions;
using GameLibrary.Services.GameData;
using GameMaker.Services.Navigation;
using GameMaker.UX.ViewModels.Popups.ConditionEditor;
using GameMaker.UX.ViewModels.Popups.EntityEditor;
using MercuryLibrary.WinUI3Components;
using Microsoft.UI.Xaml.Controls;

namespace GameMaker.UX.ViewModels.Popups.RandomLineEditor;

/// <summary>
/// Edits a Random Line (DialogueSystem.md 3.2): its lines and the condition each needs to be picked. Works on copies;
/// Apply puts them back, keeping each line's actions. A line's actions (usually one Dialogue block) are added in the
/// page list, where each line shows like a Switch's case.
/// </summary>
public class RandomLineEditorViewModel : PropertyChangedUpdater
{
    #region Fields

    private readonly RandomLineAction _action;
    private readonly IGameDataService _gameDataService;
    private readonly INavigationService _navigationService;

    #endregion

    #region Construction

    public RandomLineEditorViewModel(RandomLineAction action, IGameDataService gameDataService, INavigationService navigationService)
    {
        _action = action;
        _gameDataService = gameDataService;
        _navigationService = navigationService;
        foreach (var line in action.Lines) Lines.Add(new RandomLineRow(line));

        // a new Random Line starts with two lines, the least that makes it random
        if (Lines.Count == 0)
        {
            Lines.Add(new RandomLineRow(null));
            Lines.Add(new RandomLineRow(null));
        }

        Renumber();
        SelectedLineIndex = 0;
    }

    #endregion

    #region Properties

    public ObservableCollection<RandomLineRow> Lines { get; } = [];

    public int SelectedLineIndex
    {
        get;
        set
        {
            if (!SetField(ref field, value)) return;
            OnPropertyChanged(nameof(HasSelectedLine));
            OnPropertyChanged(nameof(SelectedHasCondition));
        }
    }

    public bool HasSelectedLine => SelectedLineIndex >= 0 && SelectedLineIndex < Lines.Count;

    public bool SelectedHasCondition => SelectedLine()?.Condition is not null;

    #endregion

    #region Commands

    public RelayCommand AddLineCommand => field ??= new RelayCommand(AddLine);

    public RelayCommand RemoveLineCommand => field ??= new RelayCommand(RemoveLine);

    public AsyncRelayCommand<string> SetConditionCommand => field ??= new AsyncRelayCommand<string>(SetCondition);

    public AsyncRelayCommand EditConditionCommand => field ??= new AsyncRelayCommand(EditCondition);

    public RelayCommand ClearConditionCommand => field ??= new RelayCommand(ClearCondition);

    #endregion

    #region Methods

    /// <summary>Puts the edits on the Random Line. A line keeps its actions; a removed line's actions go with it.</summary>
    public void Apply()
    {
        var lines = Lines.Select(x => x.ToLine()).ToList();
        _action.Lines.Clear();
        foreach (var line in lines) _action.Lines.Add(line);
    }

    #endregion

    #region Private Methods

    private RandomLineRow? SelectedLine() => HasSelectedLine ? Lines[SelectedLineIndex] : null;

    private void AddLine()
    {
        Lines.Add(new RandomLineRow(null));
        Renumber();
        SelectedLineIndex = Lines.Count - 1;
    }

    private void RemoveLine()
    {
        if (!HasSelectedLine) return;
        var index = SelectedLineIndex;
        Lines.RemoveAt(index);
        Renumber();
        SelectedLineIndex = Math.Min(index, Lines.Count - 1);
    }

    // a new condition of the kind picked, kept when the condition editor is closed with Done
    private async Task SetCondition(string key)
    {
        if (SelectedLine() is not { } line || ActionLists.ConditionListEditor.CreateCondition(key) is not { } condition) return;
        if (await ShowConditionEditor(condition) != ContentDialogResult.Primary) return;

        line.Condition = condition;
        OnPropertyChanged(nameof(SelectedHasCondition));
    }

    // edits a copy, so Cancel leaves the condition as it was
    private async Task EditCondition()
    {
        if (SelectedLine() is not { Condition: { } condition } line) return;

        var copy = RandomLineRow.Copy(condition);
        if (await ShowConditionEditor(copy) != ContentDialogResult.Primary) return;
        line.Condition = copy;
    }

    private void ClearCondition()
    {
        if (SelectedLine() is not { } line) return;
        line.Condition = null;
        OnPropertyChanged(nameof(SelectedHasCondition));
    }

    private async Task<ContentDialogResult> ShowConditionEditor(Condition condition) =>
        await _navigationService.ShowConditionEditorPopup(new ConditionEditorViewModel(condition, _gameDataService));

    private void Renumber()
    {
        for (var i = 0; i < Lines.Count; i++) Lines[i].Number = i + 1;
    }

    #endregion
}

/// <summary>A line as the Random Line editor shows it: its number, its condition and how many actions it holds.</summary>
public class RandomLineRow : PropertyChangedUpdater
{
    private readonly RandomLine? _source;

    public RandomLineRow(RandomLine? source)
    {
        _source = source;

        // a copy, so the editor's Cancel leaves the line's condition as it was
        Condition = source?.Condition is { } condition ? Copy(condition) : null;
    }

    public int Number
    {
        get;
        set
        {
            if (!SetField(ref field, value)) return;
            OnPropertyChanged(nameof(NumberText));
        }
    }

    public string NumberText => $"Line {Number}";

    public Condition? Condition
    {
        get;
        set
        {
            if (!SetField(ref field, value)) return;
            OnPropertyChanged(nameof(ConditionText));
        }
    }

    public string ConditionText => Condition is null ? "Always" : $"When {Condition}";

    public string ActionsText => _source?.Actions.Count is > 0 and var count ? count == 1 ? "1 action" : $"{count} actions" : "No actions yet";

    public RandomLine ToLine()
    {
        var line = _source ?? new RandomLine();
        line.Condition = Condition;
        return line;
    }

    public static Condition Copy(Condition condition)
    {
        var copy = JsonSerializer.Deserialize<Condition>(JsonSerializer.Serialize(condition))!;
        copy.Guid = Guid.NewGuid();
        return copy;
    }
}
