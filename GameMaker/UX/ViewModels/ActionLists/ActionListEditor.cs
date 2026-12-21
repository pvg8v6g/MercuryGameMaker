using System.Collections.ObjectModel;
using System.Text.Json;
using GameLibrary.Commands;
using GameLibrary.Enumerations;
using GameLibrary.Models;
using GameLibrary.Models.Actions;
using GameLibrary.Models.GameMaps;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Graphics;
using GameLibrary.Services.Location;
using GameLibrary.Utilities;
using GameMaker.Services.Navigation;
using GameMaker.UX.Components.EngineListView;
using GameMaker.UX.Utilities;
using GameMaker.UX.ViewModels.Popups.ActionEditor;
using GameMaker.UX.ViewModels.Popups.BranchActionEditor;
using GameMaker.UX.ViewModels.Popups.DialogueEditor;
using GameMaker.UX.ViewModels.Popups.EntityEditor;
using GameMaker.UX.ViewModels.Popups.MovementRouteEditor;
using GameMaker.UX.ViewModels.Popups.RandomLineEditor;
using GameMaker.UX.ViewModels.Popups.SwitchEditor;
using MercuryLibrary.WinUI3Components;
using Microsoft.UI.Xaml.Media;
using ContentDialogResult = Microsoft.UI.Xaml.Controls.ContentDialogResult;

namespace GameMaker.UX.ViewModels.ActionLists;

/// <summary>
/// Edits one list of page actions as the flat, indented rows an EngineListView shows: an If's sections, a Switch's
/// cases and a Random Line's lines each get an "add here" row, rows drag to move (into and out of sections), and each
/// kind of action opens its own editor. Shared by a map entity's page and a conversation's talk and refusal, so every
/// action list in the editor works the same way. Set <see cref="Actions"/> to the list to edit; null shows nothing.
/// </summary>
public class ActionListEditor : PropertyChangedUpdater
{
    #region Construction

    // Accent brushes used to visually segregate the action categories in the "Add" menu. The hex values live on the
    // ActionColor enum (like GameColor) and are interpreted into brushes here.
    private static readonly Brush MessageBrush = ActionColor.Message.ToBrush();
    private static readonly Brush FlowBrush = ActionColor.Flow.ToBrush();
    private static readonly Brush PartyBrush = ActionColor.Party.ToBrush();
    private static readonly Brush ActorBrush = ActionColor.Actor.ToBrush();
    private static readonly Brush EntityBrush = ActionColor.Entity.ToBrush();
    private static readonly Brush MediaBrush = ActionColor.Media.ToBrush();
    private static readonly Brush SystemBrush = ActionColor.System.ToBrush();

    private readonly IGameDataService _gameDataService;
    private readonly IGraphicsService _graphicsService;
    private readonly ILocationService _locationService;
    private readonly INavigationService _navigationService;
    private bool _insertAbove;

    // the map the actions run on (a map entity's own map), for entity pickers and the transfer's map preview. A
    // conversation runs wherever it's played, so it has none
    private readonly GameMap? _map;
    private readonly IReadOnlyList<Entity> _mapEntities;
    private readonly string _graphicsDirectory;

    // the BGS folder's sounds, for weather, and the SFX folder's, for thunder
    private readonly string[] _bgsFiles;
    private readonly string[] _sfxFiles;

    public ActionListEditor(
        IGameDataService gameDataService,
        IGraphicsService graphicsService,
        ILocationService locationService,
        INavigationService navigationService,
        GameMap? map)
    {
        _gameDataService = gameDataService;
        _graphicsService = graphicsService;
        _locationService = locationService;
        _navigationService = navigationService;
        _map = map;
        _mapEntities = [.. map?.Entities ?? []];
        _graphicsDirectory = locationService.GraphicsDirectory!;
        _bgsFiles = AudioFiles.InFolder(Path.Combine(locationService.GameDirectory!, "Media", "BGS"));
        _sfxFiles = AudioFiles.InFolder(Path.Combine(locationService.GameDirectory!, "Media", "SFX"));
    }

    #endregion

    #region Properties

    public ObservableCollection<PageAction>? Actions
    {
        get;
        set
        {
            if (field == value) return;
            SetField(ref field, value);
            _insertAbove = false;
            SelectedRowIndex = -1;
            RebuildRows();
        }
    }

    // the map page the actions are on, for the Dialogue editor's preview of the page's face; null for a conversation
    public Page? Page { get; set; }

    public ObservableCollection<ActionRow> Rows { get; } = [];

    public int SelectedRowIndex
    {
        get;
        set => SetField(ref field, value);
    } = -1;

    public PageAction? CopiedAction
    {
        get;
        private set => SetField(ref field, value);
    }

    public IReadOnlyList<EngineListNewOption> NewOptions => field ??=
    [
        new()
        {
            Text = "Message",
            Foreground = MessageBrush,
            Children =
            [
                new() { Text = "Dialogue", Command = AddCommand, CommandParameter = "Dialogue" },
                new() { Text = "Play Conversation", Command = AddCommand, CommandParameter = "PlayConversation" },
                new() { Text = "Change Influence", Command = AddCommand, CommandParameter = "ChangeInfluence" },
                new() { Text = "Set Influence", Command = AddCommand, CommandParameter = "SetInfluence" },
                new() { Text = "Talk", Command = AddCommand, CommandParameter = "Talk" },
                new() { Text = "Random Line", Command = AddCommand, CommandParameter = "RandomLine" },
                new() { Text = "Refresh Talk Board", Command = AddCommand, CommandParameter = "RefreshTalkBoard" },
                new() { Text = "Location Tag", Command = AddCommand, CommandParameter = "LocationTag" }
            ]
        },
        new()
        {
            Text = "Flow",
            Foreground = FlowBrush,
            Children =
            [
                new() { Text = "Set Switch / Variable", Command = AddCommand, CommandParameter = "Flow" },
                new() { Text = "If", Command = AddCommand, CommandParameter = "Branch" },
                new() { Text = "Switch", Command = AddCommand, CommandParameter = "Switch" },
                new() { Text = "Exit Page Actions", Command = AddCommand, CommandParameter = "ExitProcessing" }
            ]
        },
        new()
        {
            Text = "Party",
            Foreground = PartyBrush,
            Children =
            [
                new() { Text = "Change Money", Command = AddCommand, CommandParameter = "Money" },
                new() { Text = "Change Items", Command = AddCommand, CommandParameter = "ChangeItem" },
                new() { Text = "Party", Command = AddCommand, CommandParameter = "Party" },
                new() { Text = "Recover All", Command = AddCommand, CommandParameter = "Recover" }
            ]
        },
        new()
        {
            Text = "Actor",
            Foreground = ActorBrush,
            Children =
            [
                new() { Text = "Actor Name", Command = AddCommand, CommandParameter = "ActorName" },
                new() { Text = "Actor Description", Command = AddCommand, CommandParameter = "ActorDescription" },
                new() { Text = "Actor Image", Command = AddCommand, CommandParameter = "ActorImage" },
                new() { Text = "Actor Attribute", Command = AddCommand, CommandParameter = "ActorAttribute" },
                new() { Text = "Actor Life", Command = AddCommand, CommandParameter = "ActorLife" },
                new() { Text = "Actor Mana", Command = AddCommand, CommandParameter = "ActorMana" },
                new() { Text = "Actor Experience", Command = AddCommand, CommandParameter = "ActorExperience" },
                new() { Text = "Actor Level", Command = AddCommand, CommandParameter = "ActorLevel" },
                new() { Text = "Actor Arte", Command = AddCommand, CommandParameter = "ActorArte" },
                new() { Text = "Actor Equipment", Command = AddCommand, CommandParameter = "ActorEquipment" },
                new() { Text = "Actor States", Command = AddCommand, CommandParameter = "ActorState" }
            ]
        },
        new()
        {
            Text = "Entity",
            Foreground = EntityBrush,
            Children =
            [
                new() { Text = "Entity Transfer", Command = AddCommand, CommandParameter = "EntityTransfer" },
                new() { Text = "Entity States", Command = AddCommand, CommandParameter = "EntityState" },
                new() { Text = "Entity Movement", Command = AddMovementRouteCommand },
                new() { Text = "Entity Erase", Command = AddCommand, CommandParameter = "EntityErase" },
                new() { Text = "Entity Animation", Command = AddCommand, CommandParameter = "EntityAnimation" },
                new() { Text = "Entity Balloon Icon", Command = AddCommand, CommandParameter = "EntityBalloonIcon" },
                new() { Text = "Entity Opacity", Command = AddCommand, CommandParameter = "EntityOpacity" },
                new() { Text = "Entity Tint", Command = AddCommand, CommandParameter = "EntityTint" }
            ]
        },
        new()
        {
            Text = "Media / Screen",
            Foreground = MediaBrush,
            Children =
            [
                new() { Text = "Play Media", Command = AddCommand, CommandParameter = "PlayMedia" },
                new() { Text = "Fade Media", Command = AddCommand, CommandParameter = "FadeMedia" },
                new() { Text = "Scroll Map", Command = AddCommand, CommandParameter = "ScrollMap" },
                new() { Text = "Screen Fade", Command = AddCommand, CommandParameter = "ScreenFade" },
                new() { Text = "Weather", Command = AddCommand, CommandParameter = "Weather" },
                new() { Text = "Set Time", Command = AddCommand, CommandParameter = "TimeOfDay" },
                new() { Text = "Set Water Level", Command = AddCommand, CommandParameter = "WaterLevel" },
                new() { Text = "Water Splash", Command = AddCommand, CommandParameter = "WaterSplash" },
                new() { Text = "Set Prop Water", Command = AddCommand, CommandParameter = "PropWater" },
                new() { Text = "Set Light", Command = AddCommand, CommandParameter = "SetLight" }
            ]
        },
        new()
        {
            Text = "System",
            Foreground = SystemBrush,
            Children =
            [
                new() { Text = "Wait", Command = AddCommand, CommandParameter = "Wait" },
                new() { Text = "Open Menu", Command = AddCommand, CommandParameter = "Menu" },
                new() { Text = "Menu Access", Command = AddCommand, CommandParameter = "MenuAccess" },
                new() { Text = "Open Shop", Command = AddCommand, CommandParameter = "Shop" },
                new() { Text = "Save Game", Command = AddCommand, CommandParameter = "Save" },
                new() { Text = "Game Over", Command = AddCommand, CommandParameter = "GameOver" },
                new() { Text = "Start Battle", Command = AddCommand, CommandParameter = "InitiateBattle" }
            ]
        }
    ];

    #endregion

    #region Events

    // the rows were rebuilt because the list changed, for a page that describes it in words or checks it
    public event Action? Changed;

    #endregion

    #region Commands

    public AsyncRelayCommand<string> AddCommand => field ??= new AsyncRelayCommand<string>(Add);

    public AsyncRelayCommand AddMovementRouteCommand => field ??= new AsyncRelayCommand(AddMovementRoute);

    public AsyncRelayCommand EditCommand => field ??= new AsyncRelayCommand(Edit);

    public RelayCommand DeleteCommand => field ??= new RelayCommand(Delete);

    public RelayCommand CopyCommand => field ??= new RelayCommand(Copy);

    public RelayCommand PasteCommand => field ??= new RelayCommand(Paste);

    public RelayCommand<ActionRow> MoveCommand => field ??= new RelayCommand<ActionRow>(Move);

    // a double-tap asks for the next new action to go above the tapped row
    public RelayCommand DoubleTapCommand => field ??= new RelayCommand(() => _insertAbove = true);

    #endregion

    #region Methods

    /// <summary>
    /// Returns the category colour for a page action, matching the colour-coded groups in the "Add" menu
    /// (Message=red, Flow=blue, Party=green, Actor=yellow, Entity=purple, Media/Screen=teal, System=pink). Returns null
    /// for unknown types.
    /// </summary>
    public static ActionColor? ColorForAction(PageAction action) => action switch
    {
        DialogueAction or PlayConversationAction or ChangeInfluenceAction or SetInfluenceAction or TalkAction
            or RefreshTalkBoardAction or LocationTagAction or RandomLineAction => ActionColor.Message,
        FlowAction or BranchAction or SwitchAction or ExitProcessingAction => ActionColor.Flow,
        MoneyAction or ChangeItemAction or PartyAction or RecoverAction => ActionColor.Party,
        ActorNameAction or ActorDescriptionAction or ActorImageAction or ActorAttributeAction
            or ActorLifeAction or ActorManaAction or ActorExperienceAction or ActorLevelAction
            or ActorArteAction or ActorEquipmentAction or ActorStateAction => ActionColor.Actor,
        EntityTransferAction or EntityStateAction or EntityMovementAction or EntityEraseAction
            or EntityAnimationAction or EntityBalloonIconAction or EntityOpacityAction => ActionColor.Entity,
        PlayMediaAction or FadeMediaAction or ScrollMapAction or ScreenFadeAction or WeatherAction or TimeOfDayAction
            or WaterLevelAction or WaterSplashAction or PropWaterAction or SetLightAction => ActionColor.Media,
        WaitAction or MenuAction or MenuAccessAction or ShopAction or SaveAction or GameOverAction
            or InitiateBattleAction => ActionColor.System,
        _ => null
    };

    /// <summary>Rebuilds the rows from the list, after something outside this editor changed it.</summary>
    public void Refresh() => RebuildRows();

    #endregion

    #region Private Methods

    private void Delete()
    {
        _insertAbove = false;
        if (SelectedRow() is not { Action: { } action } row) return;

        CollectionFor(row).Remove(action);
        RebuildRows();
    }

    private void Copy()
    {
        _insertAbove = false;
        if (SelectedRow()?.Action is { } action) CopiedAction = action;
    }

    private void Paste()
    {
        if (Actions is null || CopiedAction is null) return;

        var clone = JsonSerializer.Deserialize<PageAction>(JsonSerializer.Serialize(CopiedAction));
        if (clone is null) return;

        ReassignGuids(clone);
        Insert(clone);
    }

    private async Task Add(string key)
    {
        if (Actions is null || CreateAction(key) is not { } action) return;

        // the action that will sit just above the new one, for a Switch's "Add cases from choice"
        var (target, index) = InsertPosition();
        var above = index > 0 ? target[index - 1] : null;

        if (await ShowEditorFor(action, above) != ContentDialogResult.Primary) return;

        Insert(action);
    }

    private static PageAction? CreateAction(string key) => key switch
    {
        "Dialogue" => new DialogueAction(),
        "PlayConversation" => new PlayConversationAction(),
        "ChangeInfluence" => new ChangeInfluenceAction(),
        "SetInfluence" => new SetInfluenceAction(),
        "Talk" => new TalkAction(),
        "RandomLine" => new RandomLineAction(),
        "RefreshTalkBoard" => new RefreshTalkBoardAction(),
        "LocationTag" => new LocationTagAction(),
        "Flow" => new FlowAction(),
        "Branch" => new BranchAction(),
        "Switch" => new SwitchAction(),
        "ExitProcessing" => new ExitProcessingAction(),
        "Wait" => new WaitAction(),
        "Money" => new MoneyAction(),
        "ChangeItem" => new ChangeItemAction(),
        "Party" => new PartyAction(),
        "Recover" => new RecoverAction(),
        "ActorName" => new ActorNameAction(),
        "ActorDescription" => new ActorDescriptionAction(),
        "ActorImage" => new ActorImageAction(),
        "ActorLife" => new ActorLifeAction(),
        "ActorMana" => new ActorManaAction(),
        "ActorExperience" => new ActorExperienceAction(),
        "ActorLevel" => new ActorLevelAction(),
        "ActorAttribute" => new ActorAttributeAction(),
        "ActorArte" => new ActorArteAction(),
        "ActorEquipment" => new ActorEquipmentAction(),
        "ActorState" => new ActorStateAction(),
        "EntityTransfer" => new EntityTransferAction(),
        "EntityState" => new EntityStateAction(),
        "EntityErase" => new EntityEraseAction(),
        "EntityAnimation" => new EntityAnimationAction(),
        "EntityBalloonIcon" => new EntityBalloonIconAction(),
        "EntityOpacity" => new EntityOpacityAction(),
        "EntityTint" => new EntityTintAction(),
        "PlayMedia" => new PlayMediaAction(),
        "FadeMedia" => new FadeMediaAction(),
        "ScrollMap" => new ScrollMapAction(),
        "ScreenFade" => new ScreenFadeAction(),
        "Weather" => new WeatherAction(),
        "TimeOfDay" => new TimeOfDayAction(),
        "WaterLevel" => new WaterLevelAction(),
        "SetLight" => new SetLightAction(),
        "WaterSplash" => new WaterSplashAction(),
        "PropWater" => new PropWaterAction(),
        "Menu" => new MenuAction(),
        "MenuAccess" => new MenuAccessAction(),
        "Shop" => new ShopAction(),
        "Save" => new SaveAction(),
        "GameOver" => new GameOverAction(),
        "InitiateBattle" => new InitiateBattleAction(),
        _ => null
    };

    private async Task<ContentDialogResult> ShowEditorFor(PageAction action, PageAction? above)
    {
        switch (action)
        {
            case GameOverAction:
            case ExitProcessingAction:
            case RefreshTalkBoardAction:
                return ContentDialogResult.Primary;
            case BranchAction branch:
                return await _navigationService.ShowBranchActionEditorPopup(new BranchActionEditorViewModel(branch, _gameDataService, _mapEntities));
            case DialogueAction dialogue:
                return await ShowDialogueEditor(dialogue);
            case SwitchAction @switch:
            {
                var viewModel = new SwitchEditorViewModel(@switch, above as DialogueAction, _gameDataService);
                var result = await _navigationService.ShowSwitchEditorPopup(viewModel);
                if (result == ContentDialogResult.Primary) viewModel.Apply();
                return result;
            }
            case RandomLineAction random:
            {
                var viewModel = new RandomLineEditorViewModel(random, _gameDataService, _navigationService);
                var result = await _navigationService.ShowRandomLineEditorPopup(viewModel);
                if (result == ContentDialogResult.Primary) viewModel.Apply();
                return result;
            }
            case EntityMovementAction movement:
                await ShowMovementRoute(movement);
                return ContentDialogResult.Primary;
            default:
                return await _navigationService.ShowActionEditorPopup(
                    new ActionEditorViewModel(action, _gameDataService, _mapEntities, _bgsFiles, _sfxFiles, _graphicsService, _graphicsDirectory, _map,
                        Path.Combine(_locationService.GameDirectory!, "Media")));
        }
    }

    // the editor works on a copy, Done puts it back on the action
    private async Task<ContentDialogResult> ShowDialogueEditor(DialogueAction dialogue)
    {
        var viewModel = new DialogueEditorViewModel(dialogue, Page, _gameDataService, _graphicsService, _locationService);
        var result = await _navigationService.ShowDialogueEditorPopup(viewModel);
        if (result == ContentDialogResult.Primary) viewModel.Apply();
        else viewModel.Close();
        return result;
    }

    private async Task AddMovementRoute()
    {
        if (Actions is null) return;

        // the route is edited first and inserted after, so its row is built with the steps it ended up with
        var action = new EntityMovementAction();
        await ShowMovementRoute(action);

        Insert(action);
    }

    private async Task Edit()
    {
        _insertAbove = false;
        if (SelectedRow() is not { Action: { } action } row) return;

        var list = CollectionFor(row);
        var index = list.IndexOf(action);
        await ShowEditorFor(action, index > 0 ? list[index - 1] : null);
        RebuildRows();
        SelectRow(action);
    }

    private async Task ShowMovementRoute(EntityMovementAction action)
    {
        var viewModel = new MovementRouteEditorViewModel(action, _mapEntities, _gameDataService, _navigationService);
        await _navigationService.ShowMovementRouteEditorPopup(viewModel);
    }

    private ActionRow? SelectedRow() => SelectedRowIndex >= 0 && SelectedRowIndex < Rows.Count ? Rows[SelectedRowIndex] : null;

    private ObservableCollection<PageAction> CollectionFor(ActionRow row) => row.List ?? Actions!;

    private void Insert(PageAction action)
    {
        if (Actions is null) return;

        var (target, index) = InsertPosition();
        _insertAbove = false;
        target.Insert(index, action);
        RebuildRows();
        SelectRow(action);
    }

    // where a new action goes: after the selected action (above it after a double-tap), at the end of the section of a
    // selected blank row, at the top of the section a selected Else, Case or Otherwise starts, after the If or Switch a
    // selected End closes, and at the end of the list when nothing is selected
    private (ObservableCollection<PageAction> Target, int Index) InsertPosition()
    {
        var row = SelectedRow();
        if (row is null) return (Actions!, Actions!.Count);

        var target = CollectionFor(row);
        switch (row.Kind)
        {
            case ActionRowKind.Else or ActionRowKind.Case or ActionRowKind.Otherwise:
                return (target, 0);
            case ActionRowKind.End:
                return (target, row.Parent is not null && target.IndexOf(row.Parent) is >= 0 and var parent ? parent + 1 : target.Count);
            case ActionRowKind.Normal when row.Action is not null && target.IndexOf(row.Action) is >= 0 and var existing:
                return (target, _insertAbove ? existing : existing + 1);
            default:
                return (target, target.Count);
        }
    }

    // a row was dragged to a new place in the flat list. The action goes wherever the row it now sits above belongs:
    // above that action in its list, at the end of a section when it's above that section's blank row (or the Else,
    // Case, Otherwise or End after it), and at the end of the list when it's last. So dragging a row past an End takes
    // it out of the If or Switch, and dragging it between their rows puts it in. An If or Switch moves with everything
    // inside it. Anything that isn't a real action, or one dropped inside itself, goes back where it was
    private void Move(ActionRow row)
    {
        var newIndex = Rows.IndexOf(row);
        if (Actions is null || row is not { Kind: ActionRowKind.Normal, Action: { } action } || newIndex < 0)
        {
            RebuildRows();
            return;
        }

        var next = newIndex + 1 < Rows.Count ? Rows[newIndex + 1] : null;
        var (target, before) = DropTarget(next);
        if (PageActions.ListsWithin(action).Contains(target))
        {
            RebuildRows();
            SelectRow(action);
            return;
        }

        CollectionFor(row).Remove(action);
        var index = before is not null && target.IndexOf(before) is >= 0 and var found ? found : target.Count;
        target.Insert(index, action);
        RebuildRows();
        SelectRow(action);
    }

    // the list a row dropped above this one goes into, and the action it goes before (none: the end of that list)
    private (ObservableCollection<PageAction> Target, PageAction? Before) DropTarget(ActionRow? next)
    {
        switch (next)
        {
            case null:
                return (Actions!, null);
            case { Kind: ActionRowKind.Normal, Action: { } action }:
                return (CollectionFor(next), action);
            case { Kind: ActionRowKind.Blank }:
                return (CollectionFor(next), null);

            // just above a marker is the end of the section before it
            case { IsMarker: true, PreviousList: { } previous }:
                return (previous, null);

            // just above a Switch's first case: the top of that case
            case { Kind: ActionRowKind.Case, List: { } first }:
                return (first, first.FirstOrDefault());

            // just above the End of a Switch with no sections: straight after the Switch
            case { Kind: ActionRowKind.End, Parent: { } parent }:
                var list = CollectionFor(next);
                var index = list.IndexOf(parent) + 1;
                return (list, index > 0 && index < list.Count ? list[index] : null);
            default:
                return (Actions!, null);
        }
    }

    private void SelectRow(PageAction action)
    {
        for (var i = 0; i < Rows.Count; i++)
        {
            if (Rows[i].Action != action) continue;

            SelectedRowIndex = i;
            return;
        }
    }

    private void RebuildRows()
    {
        Rows.Clear();
        if (Actions is not null)
        {
            BuildInto(Actions, null, 0);
            Rows.Add(new ActionRow { Kind = ActionRowKind.Blank, Indent = 0 });
        }

        Changed?.Invoke();
    }

    // an If shows its two sections, a Switch its cases and Otherwise, each section with an "add here" row at its end.
    // A Switch's cases are indented under it with their actions under them, like the script reads
    private void BuildInto(ObservableCollection<PageAction> list, PageAction? parent, int indent)
    {
        foreach (var action in list)
        {
            Rows.Add(new ActionRow { Action = action, Indent = indent, Parent = parent, List = list });

            switch (action)
            {
                case BranchAction branch:
                {
                    Section(branch.BranchActions, branch, indent + 1);
                    var previous = branch.BranchActions;
                    if (branch.ElseBranch)
                    {
                        Rows.Add(new ActionRow { Kind = ActionRowKind.Else, Indent = indent, Parent = branch, List = branch.ElseActions, PreviousList = previous });
                        Section(branch.ElseActions, branch, indent + 1);
                        previous = branch.ElseActions;
                    }

                    Rows.Add(new ActionRow { Kind = ActionRowKind.End, Indent = indent, Parent = branch, List = list, PreviousList = previous });
                    break;
                }
                case SwitchAction @switch:
                {
                    ObservableCollection<PageAction>? previous = null;
                    foreach (var @case in @switch.Cases)
                    {
                        Rows.Add(new ActionRow { Kind = ActionRowKind.Case, Indent = indent + 1, Parent = @switch, List = @case.Actions, PreviousList = previous, Case = @case });
                        Section(@case.Actions, @switch, indent + 2);
                        previous = @case.Actions;
                    }

                    if (@switch.HasOtherwise)
                    {
                        Rows.Add(new ActionRow { Kind = ActionRowKind.Otherwise, Indent = indent + 1, Parent = @switch, List = @switch.OtherwiseActions, PreviousList = previous });
                        Section(@switch.OtherwiseActions, @switch, indent + 2);
                        previous = @switch.OtherwiseActions;
                    }

                    Rows.Add(new ActionRow { Kind = ActionRowKind.End, Indent = indent, Parent = @switch, List = list, PreviousList = previous });
                    break;
                }
                case RandomLineAction random:
                {
                    // each line shows like a Switch's case, with its actions under it
                    ObservableCollection<PageAction>? previous = null;
                    for (var i = 0; i < random.Lines.Count; i++)
                    {
                        var line = random.Lines[i];
                        Rows.Add(new ActionRow { Kind = ActionRowKind.Case, Indent = indent + 1, Parent = random, List = line.Actions, PreviousList = previous, Label = line.Describe(i + 1) });
                        Section(line.Actions, random, indent + 2);
                        previous = line.Actions;
                    }

                    Rows.Add(new ActionRow { Kind = ActionRowKind.End, Indent = indent, Parent = random, List = list, PreviousList = previous });
                    break;
                }
            }
        }
    }

    private void Section(ObservableCollection<PageAction> list, PageAction parent, int indent)
    {
        BuildInto(list, parent, indent);
        Rows.Add(new ActionRow { Kind = ActionRowKind.Blank, Indent = indent, Parent = parent, List = list });
    }

    private static void ReassignGuids(PageAction action)
    {
        action.Guid = Guid.NewGuid();
        foreach (var child in PageActions.Lists(action).SelectMany(x => x)) ReassignGuids(child);
    }

    #endregion
}
