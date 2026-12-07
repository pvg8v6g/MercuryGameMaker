using System.Collections.ObjectModel;
using GameLibrary.Commands;
using GameLibrary.Dialogue;
using GameLibrary.Models.Actions;
using GameLibrary.Services.GameData;
using GameMaker.UX.ViewModels.Popups.DialogueEditor;
using MercuryLibrary.WinUI3Components;

namespace GameMaker.UX.ViewModels.Popups.SwitchEditor;

/// <summary>
/// Edits a Switch (DialogueSystem.md 8.7): the variable, its cases and whether it has an Otherwise. Works on a copy
/// of the cases; Apply puts them back, keeping each case's actions. When the block just above asks a Choose, the
/// cases can be made from its options.
/// </summary>
public class SwitchEditorViewModel : PropertyChangedUpdater
{
    #region Fields

    private readonly SwitchAction _action;

    // the Choose the Dialogue block just above asks, if it does
    private readonly DialogueQuestion? _choice;

    #endregion

    #region Construction

    public SwitchEditorViewModel(SwitchAction action, DialogueAction? above, IGameDataService gameDataService)
    {
        _action = action;
        Variable = action.Variable;
        HasOtherwise = action.HasOtherwise;
        Variables = GameNames.Variables(gameDataService);
        foreach (var @case in action.Cases) Cases.Add(new SwitchCaseRow(@case));
        SelectedCaseIndex = Cases.Count > 0 ? 0 : -1;

        if (above is not null && DialogueParser.Parse(above.Script).Question is { Kind: DialogueQuestionKind.Choose, Variable: { Length: > 0 } } question)
        {
            _choice = question;
        }
    }

    #endregion

    #region Properties

    public string? Variable
    {
        get;
        set
        {
            if (!SetField(ref field, value)) return;
            OnPropertyChanged(nameof(CanAddFromChoice));
        }
    }

    public bool HasOtherwise
    {
        get;
        set => SetField(ref field, value);
    }

    // the variables already used in the game, to pick from
    public string[] Variables { get; }

    public ObservableCollection<SwitchCaseRow> Cases { get; } = [];

    public int SelectedCaseIndex
    {
        get;
        set
        {
            if (!SetField(ref field, value)) return;
            OnPropertyChanged(nameof(HasSelectedCase));
        }
    }

    public bool HasSelectedCase => SelectedCaseIndex >= 0 && SelectedCaseIndex < Cases.Count;

    // offered when the block above asks a Choose, and the Switch isn't already on another variable
    public bool CanAddFromChoice => _choice?.Variable is { } choice
        && (string.IsNullOrWhiteSpace(Variable) || string.Equals(Variable.Trim(), choice, StringComparison.OrdinalIgnoreCase));

    public string AddFromChoiceText => _choice is null ? string.Empty : $"Add cases from choice ({_choice.Options.Count} options)";

    #endregion

    #region Commands

    public RelayCommand AddCaseCommand => field ??= new RelayCommand(AddCase);

    public RelayCommand RemoveCaseCommand => field ??= new RelayCommand(RemoveCase);

    public RelayCommand AddFromChoiceCommand => field ??= new RelayCommand(AddFromChoice);

    #endregion

    #region Methods

    /// <summary>Puts the edits on the Switch. A case keeps its actions; a removed case's actions go with it.</summary>
    public void Apply()
    {
        _action.Variable = string.IsNullOrWhiteSpace(Variable) ? null : Variable.Trim();
        _action.HasOtherwise = HasOtherwise;

        var cases = Cases.Select(x => x.ToCase()).ToList();
        _action.Cases.Clear();
        foreach (var @case in cases) _action.Cases.Add(@case);
    }

    #endregion

    #region Private Methods

    private void AddCase()
    {
        // the next number after the highest numbered case
        var next = Cases.SelectMany(x => x.ValueList).Select(x => int.TryParse(x, out var number) ? number : 0).DefaultIfEmpty(0).Max() + 1;
        Cases.Add(new SwitchCaseRow(null) { ValuesText = next.ToString() });
        SelectedCaseIndex = Cases.Count - 1;
    }

    private void RemoveCase()
    {
        if (!HasSelectedCase) return;
        var index = SelectedCaseIndex;
        Cases.RemoveAt(index);
        SelectedCaseIndex = Math.Min(index, Cases.Count - 1);
    }

    // one case per option, labelled with its text; a case already holding the option's number keeps its actions and
    // takes the new label. A choice that can be cancelled also gets a case for 0
    private void AddFromChoice()
    {
        if (_choice is null) return;

        Variable = _choice.Variable;
        foreach (var option in _choice.Options)
        {
            var value = option.Number.ToString();
            var label = DialogueParser.PlainText(option.Runs).Trim().Trim('"', '“', '”');
            if (Cases.FirstOrDefault(x => x.ValueList.Contains(value)) is { } existing) existing.Label = label;
            else Cases.Add(new SwitchCaseRow(null) { ValuesText = value, Label = label });
        }

        if (_choice.CanCancel && !Cases.Any(x => x.ValueList.Contains("0")))
        {
            Cases.Add(new SwitchCaseRow(null) { ValuesText = "0", Label = "Cancelled" });
        }

        SelectedCaseIndex = Cases.Count > 0 ? 0 : -1;
    }

    #endregion
}

/// <summary>A case as the Switch editor shows it: its values written together ("1, 3") and its label.</summary>
public class SwitchCaseRow(SwitchCase? source) : PropertyChangedUpdater
{
    public string ValuesText
    {
        get;
        set => SetField(ref field, value);
    } = source is null ? string.Empty : string.Join(", ", source.Values);

    public string? Label
    {
        get;
        set => SetField(ref field, value);
    } = source?.Label;

    public string ActionsText => source?.Actions.Count is > 0 and var count ? count == 1 ? "1 action" : $"{count} actions" : "No actions yet";

    public IEnumerable<string> ValueList => ValuesText.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public SwitchCase ToCase()
    {
        var @case = source ?? new SwitchCase();
        @case.Values.Clear();
        foreach (var value in ValueList) @case.Values.Add(value);
        @case.Label = string.IsNullOrWhiteSpace(Label) ? null : Label.Trim();
        return @case;
    }
}
