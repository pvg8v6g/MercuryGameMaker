using System.Collections.ObjectModel;
using System.Text.Json;
using GameLibrary.Commands;
using GameLibrary.Models.Conditions;
using GameLibrary.Services.GameData;
using GameMaker.Services.Navigation;
using GameMaker.UX.Components.EngineListView;
using GameMaker.UX.ViewModels.Popups.ConditionEditor;
using MercuryLibrary.WinUI3Components;
using ContentDialogResult = Microsoft.UI.Xaml.Controls.ContentDialogResult;

namespace GameMaker.UX.ViewModels.ActionLists;

/// <summary>
/// Edits one list of conditions in an EngineListView: add (from the New menu, each kind opening the condition editor
/// first), edit, copy, paste and delete. Shared by a map entity's page and a conversation's Conditions, Expiry and
/// Requirement, so every condition list in the editor works the same way. Set <see cref="Conditions"/> to the list to
/// edit; null shows nothing.
/// </summary>
public class ConditionListEditor(IGameDataService gameDataService, INavigationService navigationService, bool allowsSelfSwitch = true)
    : PropertyChangedUpdater
{
    #region Properties

    public ObservableCollection<Condition>? Conditions
    {
        get;
        set
        {
            if (!SetField(ref field, value)) return;
            SelectedIndex = -1;
        }
    }

    public int SelectedIndex
    {
        get;
        set => SetField(ref field, value);
    } = -1;

    public Condition? CopiedCondition
    {
        get;
        private set => SetField(ref field, value);
    }

    // a conversation has no entity of its own, so it can't check a self switch
    public IReadOnlyList<EngineListNewOption> NewOptions => field ??=
    [
        .. allowsSelfSwitch ? [new EngineListNewOption { Text = "Self Switch", Command = AddCommand, CommandParameter = "SelfSwitch" }] : Array.Empty<EngineListNewOption>(),
        new() { Text = "Switch", Command = AddCommand, CommandParameter = "Switch" },
        new() { Text = "Variable", Command = AddCommand, CommandParameter = "Variable" },
        new() { Text = "Item", Command = AddCommand, CommandParameter = "Item" },
        new() { Text = "Actor", Command = AddCommand, CommandParameter = "Actor" },
        new() { Text = "Conversation Seen", Command = AddCommand, CommandParameter = "Seen" },
        new() { Text = "Influence", Command = AddCommand, CommandParameter = "Influence" },
        new() { Text = "Influence Tier", Command = AddCommand, CommandParameter = "Tier" },
        new() { Text = "Location Tag", Command = AddCommand, CommandParameter = "Location" },
        new() { Text = "Time of Day", Command = AddCommand, CommandParameter = "Time" }
    ];

    #endregion

    #region Events

    // the list was changed here (added, edited, pasted or deleted), for a page that describes it in words
    public event Action? Changed;

    #endregion

    #region Commands

    public AsyncRelayCommand<string> AddCommand => field ??= new AsyncRelayCommand<string>(Add);

    public AsyncRelayCommand EditCommand => field ??= new AsyncRelayCommand(Edit);

    public RelayCommand CopyCommand => field ??= new RelayCommand(Copy);

    public RelayCommand PasteCommand => field ??= new RelayCommand(Paste);

    public RelayCommand DeleteCommand => field ??= new RelayCommand(Delete);

    #endregion

    #region Methods

    // also used by the Random Line editor for a line's condition
    public static Condition? CreateCondition(string key) => key switch
    {
        "SelfSwitch" => new SelfSwitchCondition(),
        "Switch" => new SwitchCondition(),
        "Variable" => new VariableCondition(),
        "Item" => new ItemCondition(),
        "Actor" => new ActorCondition(),
        "Seen" => new SeenCondition(),
        "Influence" => new InfluenceCondition(),
        "Tier" => new TierCondition(),
        "Location" => new LocationCondition(),
        "Time" => new TimeCondition(),
        _ => null
    };

    #endregion

    #region Private Methods

    private async Task Add(string key)
    {
        if (Conditions is null || CreateCondition(key) is not { } condition) return;
        if (await ShowEditor(condition) != ContentDialogResult.Primary) return;

        Conditions.Add(condition);
        SelectedIndex = Conditions.Count - 1;
        Changed?.Invoke();
    }

    private async Task Edit()
    {
        if (Selected() is not { } condition) return;

        await ShowEditor(condition);
        Changed?.Invoke();
    }

    private void Copy()
    {
        if (Selected() is { } condition) CopiedCondition = condition;
    }

    private void Paste()
    {
        if (Conditions is null || CopiedCondition is null) return;

        var clone = JsonSerializer.Deserialize<Condition>(JsonSerializer.Serialize(CopiedCondition));
        if (clone is null) return;

        clone.Guid = Guid.NewGuid();
        Conditions.Add(clone);
        SelectedIndex = Conditions.Count - 1;
        Changed?.Invoke();
    }

    private void Delete()
    {
        if (Conditions is null || Selected() is null) return;

        Conditions.RemoveAt(SelectedIndex);
        Changed?.Invoke();
    }

    private Condition? Selected() =>
        Conditions is not null && SelectedIndex >= 0 && SelectedIndex < Conditions.Count ? Conditions[SelectedIndex] : null;

    private async Task<ContentDialogResult> ShowEditor(Condition condition) =>
        await navigationService.ShowConditionEditorPopup(new ConditionEditorViewModel(condition, gameDataService));

    #endregion
}
