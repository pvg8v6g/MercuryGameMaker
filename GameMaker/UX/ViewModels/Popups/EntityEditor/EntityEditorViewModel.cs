using System.Collections.ObjectModel;
using System.Text.Json;
using GameLibrary.Commands;
using GameLibrary.Enumerations;
using GameLibrary.Models;
using GameLibrary.Models.Actions;
using GameLibrary.Models.Movements;
using GameLibrary.Models.Conditions;
using GameLibrary.Models.Modules;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Graphics;
using GameLibrary.Services.Location;
using GameLibrary.Services.Json;
using GameLibrary.Utilities;
using GameLibrary.Utilities.Calculations;
using GameLibrary.Utilities.ComponentModels;
using GameMaker.Services.Navigation;
using GameMaker.UX.Components.EngineListView;
using GameMaker.UX.Models.Choices;
using GameMaker.UX.Models.Hitboxes;
using GameMaker.UX.Utilities;
using GameMaker.UX.ViewModels.Popups.ActionEditor;
using GameMaker.UX.ViewModels.Popups.BranchActionEditor;
using GameMaker.UX.ViewModels.Popups.ConditionEditor;
using GameMaker.UX.ViewModels.Popups.MovementRouteEditor;
using Microsoft.UI.Xaml.Media;
using ContentDialogResult = Microsoft.UI.Xaml.Controls.ContentDialogResult;
using GameLibrary.Utilities.Collections;

namespace GameMaker.UX.ViewModels.Popups.EntityEditor;

public class EntityEditorViewModel : BaseViewModel<Page>
{
    #region Construction

    // Accent brushes used to visually segregate the action categories in the "Add" menu,
    // mirroring the colour-coded action buttons in the Java editor. The hex values live on
    // the ActionColor enum (like GameColor) and are interpreted into brushes here.
    private static readonly Brush MessageBrush = ActionColor.Message.ToBrush();
    private static readonly Brush FlowBrush = ActionColor.Flow.ToBrush();
    private static readonly Brush PartyBrush = ActionColor.Party.ToBrush();
    private static readonly Brush ActorBrush = ActionColor.Actor.ToBrush();
    private static readonly Brush EntityBrush = ActionColor.Entity.ToBrush();
    private static readonly Brush MediaBrush = ActionColor.Media.ToBrush();
    private static readonly Brush SystemBrush = ActionColor.System.ToBrush();

    /// <summary>
    /// Returns the category colour for a page action, matching the colour-coded groups in
    /// the "Add" menu (Message=red, Flow=blue, Party=green, Actor=yellow, Entity=purple,
    /// Media/Screen=teal, System=pink). Returns null for unknown types.
    /// </summary>
    public static ActionColor? ColorForAction(PageAction action) => action switch
    {
        ShowTextAction or ShowChoicesAction or InputNumberAction or SelectItemAction => ActionColor.Message,
        FlowAction or BranchAction or ExitProcessingAction => ActionColor.Flow,
        MoneyAction or ChangeItemAction or PartyAction or RecoverAction => ActionColor.Party,
        ActorNameAction or ActorDescriptionAction or ActorImageAction or ActorAttributeAction
            or ActorLifeAction or ActorManaAction or ActorExperienceAction or ActorLevelAction
            or ActorArteAction or ActorEquipmentAction or ActorStateAction => ActionColor.Actor,
        EntityTransferAction or EntityStateAction or EntityMovementAction or EntityEraseAction
            or EntityAnimationAction or EntityBalloonIconAction or EntityOpacityAction => ActionColor.Entity,
        PlayMediaAction or FadeMediaAction or ScrollMapAction or ScreenFadeAction or WeatherAction => ActionColor.Media,
        WaitAction or MenuAction or MenuAccessAction or ShopAction or SaveAction or GameOverAction
            or InitiateBattleAction => ActionColor.System,
        _ => null
    };

    /// <summary>Resolves the category accent brush for a page action, or null for unknown types.</summary>
    public static Brush? BrushForAction(PageAction action) => ColorForAction(action)?.ToBrush();

    private readonly IGameDataService _gameDataService;
    private readonly IGraphicsService _graphicsService;
    private readonly INavigationService _navigationService;
    private bool _insertAbove;
    private const string NoneText = "None";
    private readonly string[] _pathNames;
    private readonly string[] _zoneNames;
    private readonly NamedChoice[] _balloonChoices;
    private readonly IReadOnlyList<Entity> _mapEntities;

    // the BGS folder's sounds, for weather
    private readonly string[] _bgsFiles;

    // the SFX folder's sounds, for thunder
    private readonly string[] _sfxFiles;

    // arte projectiles must detonate, the editor warns when one can't
    private readonly bool _isProjectile;

    public EntityEditorViewModel(
        Entity entity,
        IGameDataService gameDataService,
        IJsonService jsonService,
        IGraphicsService graphicsService,
        ILocationService locationService,
        INavigationService navigationService,
        string kind = "Entity") : base(jsonService)
    {
        Entity = entity;
        _isProjectile = kind == "Projectile";
        FaceFolderPath = Path.Combine(locationService.GraphicsDirectory!, "Faces");
        _bgsFiles = AudioFiles.InFolder(Path.Combine(locationService.GameDirectory!, "Media", "BGS"));
        _sfxFiles = AudioFiles.InFolder(Path.Combine(locationService.GameDirectory!, "Media", "SFX"));
        Hitboxes = new HitboxEditorModel(graphicsService);
        _graphicsService = graphicsService;
        Title = $"{kind} Editor";
        NameHeader = $"{kind} Name";
        _gameDataService = gameDataService;
        _navigationService = navigationService;
        // the patrol picks from the paths and named areas on the entity's own map, None first
        var map = gameDataService.GameMaps.ById(entity.MapId);
        _pathNames = [NoneText, .. map?.PatrolPaths.Select(x => x.Name).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct() ?? []];
        _zoneNames = [NoneText, .. map?.Areas.Select(x => x.Name).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct() ?? []];
        _balloonChoices = NamedChoice.List(NoneText, gameDataService.BalloonIcons.AsEnumerable().OrderBy(x => x.Id));
        _mapEntities = [.. map?.Entities ?? []];

        if (Entity.Pages.Count == 0)
        {
            NewEntity("New Page");
        }
        else
        {
            SelectedIndex = 0;
        }
    }

    #endregion

    #region Properties

    public Entity Entity { get; }

    // the same editor edits map entities and arte projectiles
    public string Title { get; }

    public string NameHeader { get; }

    // the id move routes and pages pick it by ("001"), set by the map, not editable
    public string EntityIdText => $"{Entity.Id:000}";

    public string EntityName
    {
        get => Entity.Name;
        set
        {
            if (Entity.Name == value) return;
            Entity.Name = value;
            OnPropertyChanged();
        }
    }

    // every page shares one z so the entity doesn't jump layers when its page changes
    public double EntityZ
    {
        get => Positions.FirstOrDefault()?.Z ?? 0;
        set
        {
            if (double.IsNaN(value) || EntityZ == value) return;
            foreach (var position in Positions) position.Z = value;
            OnPropertyChanged();
        }
    }

    // a projectile with no Detonate or Hit step in any of its routes never lands its arte
    public bool ShowsDetonateWarning => _isProjectile && !Entity.Pages
        .SelectMany(x => AllActions(x.Actions))
        .OfType<EntityMovementAction>()
        .SelectMany(x => x.Route)
        .Any(x => x is DetonateMovement or HitMovement);

    private IEnumerable<PositionModule> Positions => Entity.Pages.SelectMany(x => x.Modules).OfType<PositionModule>();

    public PageTrigger[] Triggers { get; } = Enum.GetValues<PageTrigger>();

    // projectile settings only show when the editor is editing an arte projectile
    public bool IsProjectile => _isProjectile;

    public ContactTarget[] ContactTargets { get; } = Enum.GetValues<ContactTarget>();

    #endregion

    #region Page Image Properties

    // works like the face and character choosers on the actors page, the images belong to the selected page

    public string CharacterFolderPath => _graphicsService.GetCharacterPath();

    public string FaceFolderPath { get; }

    public string? CharacterName
    {
        get;
        set => SetField(ref field, value);
    }

    // the cell on the whole sheet (direction row included), the page keeps the column and the direction apart
    public int CharacterIndex
    {
        get;
        set => SetField(ref field, value);
    }

    public HitboxEditorModel Hitboxes { get; }

    // whether other entities and the player bump into this page's hitboxes
    public bool Collide
    {
        get => PageHitbox?.Collide ?? false;
        set
        {
            if (SelectedPage is null || value == Collide) return;
            PageHitboxes().Collide = value;
            OnPropertyChanged();
        }
    }

    public string? FaceName
    {
        get => PageFace?.FaceName ?? string.Empty;
        set
        {
            if (SelectedPage is null || value == FaceName) return;
            PageModule<FaceModule>().FaceName = value;
            OnPropertyChanged();
        }
    }

    public int? FaceIndex
    {
        get => PageFace?.FaceIndex;
        set
        {
            if (SelectedPage is null || value == FaceIndex) return;
            PageModule<FaceModule>().FaceIndex = value;
            OnPropertyChanged();
        }
    }

    // patrol and chase is a module the page has or doesn't, its settings are edited on the module itself
    public bool Patrols
    {
        get => Patrol is not null;
        set
        {
            if (SelectedPage is null || value == Patrols) return;
            if (value) SelectedPage.Modules.Add(new PatrolModule());
            else SelectedPage.Modules.Remove(Patrol!);
            OnPropertyChanged();
            RefreshPatrol();

            // a patroller has to be able to walk
            if (value) Moves = true;
        }
    }

    // movement is a module the page has or doesn't: without it the entity never walks (no routes, no patrol)
    public bool Moves
    {
        get => Movement is not null;
        set
        {
            if (SelectedPage is null || value == Moves) return;
            if (value) SelectedPage.Modules.Add(new MovementModule { Dashing = false });
            else SelectedPage.Modules.Remove(Movement!);
            OnPropertyChanged();
            OnPropertyChanged(nameof(Movement));
        }
    }

    public MovementModule? Movement => SelectedPage?.Modules.OfType<MovementModule>().FirstOrDefault();

    public PatrolModule? Patrol => SelectedPage?.Modules.OfType<PatrolModule>().FirstOrDefault();

    // the paths on the entity's map, to pick the one it patrols. None first
    public string[] PathNames => _pathNames;

    // a dropdown clears its pick (null) when it reloads, that never wipes the patrol's path
    public string PatrolPathName
    {
        get => Choice(_pathNames, Patrol?.PathName);
        set
        {
            // the dropdown echoes the pick back when it's told about it, only a real change goes through
            if (value is null || Patrol is null || value == PatrolPathName) return;
            Patrol.PathName = value == NoneText ? null : value;
            OnPropertyChanged();
        }
    }

    // the named areas on the entity's map, to wander in when it has no path. None first
    public string[] ZoneNames => _zoneNames;

    public string PatrolZoneName
    {
        get => Choice(_zoneNames, Patrol?.ZoneName);
        set
        {
            if (value is null || Patrol is null || value == PatrolZoneName) return;
            Patrol.ZoneName = value == NoneText ? null : value;
            OnPropertyChanged();
        }
    }

    // the balloons from the Balloon Icons settings, None first
    public NamedChoice[] BalloonChoices => _balloonChoices;

    public NamedChoice SpotBalloon
    {
        get => NamedChoice.Find(_balloonChoices, Patrol?.SpotBalloonId);
        set
        {
            if (value is null || Patrol is null || value == SpotBalloon) return;
            Patrol.SpotBalloonId = value.Id;
            OnPropertyChanged();
        }
    }

    public Page? SelectedPage => SelectedEntity;

    public ObservableCollection<Condition>? SelectedConditions => SelectedPage?.Conditions;

    public IReadOnlyList<EngineListNewOption> ConditionNewOptions =>
    [
        new() { Text = "Self Switch", Command = AddConditionCommand, CommandParameter = "SelfSwitch" },
        new() { Text = "Switch", Command = AddConditionCommand, CommandParameter = "Switch" },
        new() { Text = "Variable", Command = AddConditionCommand, CommandParameter = "Variable" },
        new() { Text = "Item", Command = AddConditionCommand, CommandParameter = "Item" },
        new() { Text = "Actor", Command = AddConditionCommand, CommandParameter = "Actor" }
    ];

    public ObservableCollection<PageAction>? SelectedActions => SelectedPage?.Actions;

    public ObservableCollection<ActionRow> ActionRows { get; } = [];

    public IReadOnlyList<EngineListNewOption> ActionNewOptions =>
    [
        new()
        {
            Text = "Message",
            Foreground = MessageBrush,
            Children =
            [
                new() { Text = "Show Text", Command = AddActionCommand, CommandParameter = "ShowText" },
                new() { Text = "Show Choices", Command = AddActionCommand, CommandParameter = "ShowChoices" },
                new() { Text = "Input Number", Command = AddActionCommand, CommandParameter = "InputNumber" },
                new() { Text = "Select Item", Command = AddActionCommand, CommandParameter = "SelectItem" }
            ]
        },
        new()
        {
            Text = "Flow",
            Foreground = FlowBrush,
            Children =
            [
                new() { Text = "Condition Control", Command = AddActionCommand, CommandParameter = "Flow" },
                new() { Text = "Branch Flow", Command = AddActionCommand, CommandParameter = "Branch" },
                new() { Text = "Exit Page Actions", Command = AddActionCommand, CommandParameter = "ExitProcessing" }
            ]
        },
        new()
        {
            Text = "Party",
            Foreground = PartyBrush,
            Children =
            [
                new() { Text = "Change Money", Command = AddActionCommand, CommandParameter = "Money" },
                new() { Text = "Change Items", Command = AddActionCommand, CommandParameter = "ChangeItem" },
                new() { Text = "Party", Command = AddActionCommand, CommandParameter = "Party" },
                new() { Text = "Recover All", Command = AddActionCommand, CommandParameter = "Recover" }
            ]
        },
        new()
        {
            Text = "Actor",
            Foreground = ActorBrush,
            Children =
            [
                new() { Text = "Actor Name", Command = AddActionCommand, CommandParameter = "ActorName" },
                new() { Text = "Actor Description", Command = AddActionCommand, CommandParameter = "ActorDescription" },
                new() { Text = "Actor Image", Command = AddActionCommand, CommandParameter = "ActorImage" },
                new() { Text = "Actor Attribute", Command = AddActionCommand, CommandParameter = "ActorAttribute" },
                new() { Text = "Actor Life", Command = AddActionCommand, CommandParameter = "ActorLife" },
                new() { Text = "Actor Mana", Command = AddActionCommand, CommandParameter = "ActorMana" },
                new() { Text = "Actor Experience", Command = AddActionCommand, CommandParameter = "ActorExperience" },
                new() { Text = "Actor Level", Command = AddActionCommand, CommandParameter = "ActorLevel" },
                new() { Text = "Actor Arte", Command = AddActionCommand, CommandParameter = "ActorArte" },
                new() { Text = "Actor Equipment", Command = AddActionCommand, CommandParameter = "ActorEquipment" },
                new() { Text = "Actor States", Command = AddActionCommand, CommandParameter = "ActorState" }
            ]
        },
        new()
        {
            Text = "Entity",
            Foreground = EntityBrush,
            Children =
            [
                new() { Text = "Entity Transfer", Command = AddActionCommand, CommandParameter = "EntityTransfer" },
                new() { Text = "Entity States", Command = AddActionCommand, CommandParameter = "EntityState" },
                new() { Text = "Entity Movement", Command = AddMovementRouteCommand },
                new() { Text = "Entity Erase", Command = AddActionCommand, CommandParameter = "EntityErase" },
                new() { Text = "Entity Animation", Command = AddActionCommand, CommandParameter = "EntityAnimation" },
                new() { Text = "Entity Balloon Icon", Command = AddActionCommand, CommandParameter = "EntityBalloonIcon" },
                new() { Text = "Entity Opacity", Command = AddActionCommand, CommandParameter = "EntityOpacity" },
                new() { Text = "Entity Tint", Command = AddActionCommand, CommandParameter = "EntityTint" }
            ]
        },
        new()
        {
            Text = "Media / Screen",
            Foreground = MediaBrush,
            Children =
            [
                new() { Text = "Play Media", Command = AddActionCommand, CommandParameter = "PlayMedia" },
                new() { Text = "Fade Media", Command = AddActionCommand, CommandParameter = "FadeMedia" },
                new() { Text = "Scroll Map", Command = AddActionCommand, CommandParameter = "ScrollMap" },
                new() { Text = "Screen Fade", Command = AddActionCommand, CommandParameter = "ScreenFade" },
                new() { Text = "Weather", Command = AddActionCommand, CommandParameter = "Weather" }
            ]
        },
        new()
        {
            Text = "System",
            Foreground = SystemBrush,
            Children =
            [
                new() { Text = "Wait", Command = AddActionCommand, CommandParameter = "Wait" },
                new() { Text = "Open Menu", Command = AddActionCommand, CommandParameter = "Menu" },
                new() { Text = "Menu Access", Command = AddActionCommand, CommandParameter = "MenuAccess" },
                new() { Text = "Open Shop", Command = AddActionCommand, CommandParameter = "Shop" },
                new() { Text = "Save Game", Command = AddActionCommand, CommandParameter = "Save" },
                new() { Text = "Game Over", Command = AddActionCommand, CommandParameter = "GameOver" },
                new() { Text = "Start Battle", Command = AddActionCommand, CommandParameter = "InitiateBattle" }
            ]
        }
    ];

    public PageAction? CopiedAction
    {
        get;
        private set => SetField(ref field, value);
    }

    public int SelectedConditionIndex
    {
        get;
        set => SetField(ref field, value);
    } = -1;

    public Condition? CopiedCondition
    {
        get;
        private set => SetField(ref field, value);
    }

    public int SelectedActionIndex
    {
        get;
        set => SetField(ref field, value);
    } = -1;

    public int SelectedActionRowIndex
    {
        get;
        set => SetField(ref field, value);
    } = -1;

    protected override ObservableCollection<Page> EntityCollection => Entity.Pages;

    #endregion

    #region Relays

    public RelayCommand<SpriteSelectedArgs> SelectCharacterCommand => field ??= new RelayCommand<SpriteSelectedArgs>(SelectCharacter);

    public AsyncRelayCommand<string> AddConditionCommand => new(AddCondition);

    public AsyncRelayCommand EditConditionCommand => new(EditCondition);

    public RelayCommand CopyConditionCommand => new(CopyCondition);

    public RelayCommand PasteConditionCommand => new(PasteCondition);

    public RelayCommand DeleteConditionCommand => new(DeleteCondition);

    public RelayCommand DeleteActionCommand => new(DeleteAction);

    public RelayCommand CopyActionCommand => new(CopyAction);

    public RelayCommand PasteActionCommand => new(PasteAction);

    public RelayCommand<ActionRow> MoveActionCommand => new(MoveAction);

    public AsyncRelayCommand AddMovementRouteCommand => new(AddMovementRoute);

    public AsyncRelayCommand<string> AddActionCommand => new(AddAction);

    public AsyncRelayCommand EditActionCommand => new(EditAction);

    public RelayCommand DoubleTapActionCommand => new(DoubleTapAction);

    #endregion

    #region Actions

    protected override void NewEntity(string? newEntityName = null)
    {
        newEntityName ??= "New Page";
        var newObject = new Page
        {
            Id = Calculations.GetNextId([.. EntityCollection.Select(x => x.Id)]),
            Name = newEntityName,
            EntityId = Entity.Guid,
            // a projectile starts moving as soon as it's fired
            PageTrigger = _isProjectile ? PageTrigger.ParallelProcess : PageTrigger.Action
        };

        var index = EntityCollection.AddSorted(newObject, x => x.Id);
        SelectedIndex = index;
    }

    protected override Task OnSelectedIndexChanged(int index)
    {
        OnPropertyChanged(nameof(SelectedPage));
        RefreshPageImages();
        OnPropertyChanged(nameof(SelectedConditions));
        OnPropertyChanged(nameof(SelectedActions));
        SelectedConditionIndex = -1;
        SelectedActionIndex = -1;
        RebuildActionRows();
        return Task.CompletedTask;
    }

    // the picked cell gives the sheet, the column and the direction the entity faces
    private void SelectCharacter(SpriteSelectedArgs args)
    {
        if (SelectedPage is null) return;

        // No Image: the page loses its image, and keeps facing the way it did
        if (string.IsNullOrEmpty(args.FileName))
        {
            foreach (var module in SelectedPage.Modules.OfType<CharacterImageModule>().ToArray()) SelectedPage.Modules.Remove(module);
            RefreshPageImages();
            return;
        }

        var image = PageModule<CharacterImageModule>();
        image.ImageName = args.FileName;
        image.Index = args.Index;
        PagePosition().Direction = args.Direction;
        RefreshPageImages();
    }

    private void RefreshPageImages()
    {
        var image = SelectedPage?.Modules.OfType<CharacterImageModule>().FirstOrDefault();
        CharacterName = image?.ImageName;
        CharacterIndex = image?.ImageName is { Length: > 0 } name
            ? _graphicsService.GetCharacterIndexFromDirection(name, image.Index, PageDirection)
            : 0;

        OnPropertyChanged(nameof(FaceName));
        OnPropertyChanged(nameof(FaceIndex));

        // hitboxes are drawn against the character, so a page only gets them once it has one
        var hitboxes = CharacterName is { Length: > 0 } ? PageHitboxes() : PageHitbox;
        _ = Hitboxes.Show(hitboxes?.Hitboxes, CharacterName, image?.Index ?? 0);
        OnPropertyChanged(nameof(Collide));
        OnPropertyChanged(nameof(Patrols));
        RefreshPatrol();
        OnPropertyChanged(nameof(Moves));
        OnPropertyChanged(nameof(Movement));
    }

    // the dropdown's own string for a saved name (a new string the dropdown can't match loops forever), None when it's gone
    private static string Choice(string[] choices, string? name)
    {
        return choices.FirstOrDefault(x => x == name) ?? choices[0];
    }

    private void RefreshPatrol()
    {
        OnPropertyChanged(nameof(Patrol));
        OnPropertyChanged(nameof(PatrolPathName));
        OnPropertyChanged(nameof(PatrolZoneName));
        OnPropertyChanged(nameof(SpotBalloon));
    }

    private Direction PageDirection => SelectedPage?.Modules.OfType<PositionModule>().FirstOrDefault()?.Direction is { } direction and not Direction.None
        ? direction
        : Direction.Down;

    private EntityHitboxModule? PageHitbox => SelectedPage?.Modules.OfType<EntityHitboxModule>().FirstOrDefault();

    // a page's first hitboxes are solid, that is what they are usually added for
    private EntityHitboxModule PageHitboxes()
    {
        if (PageHitbox is { } hitbox) return hitbox;

        var created = new EntityHitboxModule { Collide = true };
        SelectedPage!.Modules.Add(created);
        return created;
    }

    private FaceModule? PageFace => SelectedPage?.Modules.OfType<FaceModule>().FirstOrDefault();

    // the page's module of this type, added when the page doesn't have one yet
    private T PageModule<T>() where T : Module, new()
    {
        if (SelectedPage!.Modules.OfType<T>().FirstOrDefault() is { } module) return module;

        var created = new T();
        SelectedPage.Modules.Add(created);
        return created;
    }

    // a page without a position takes the entity's, so facing a new way never moves the entity
    private PositionModule PagePosition()
    {
        if (SelectedPage!.Modules.OfType<PositionModule>().FirstOrDefault() is { } position) return position;

        var source = Positions.FirstOrDefault();
        var created = new PositionModule { X = source?.X ?? 0, Y = source?.Y ?? 0, Z = source?.Z ?? 0, SortZ = source?.SortZ ?? 0 };
        SelectedPage.Modules.Add(created);
        return created;
    }

    private async Task AddCondition(string key)
    {
        if (SelectedConditions is null) return;

        var condition = CreateCondition(key);
        if (condition is null) return;

        var result = await ShowConditionEditor(condition);
        if (result != ContentDialogResult.Primary) return;

        SelectedConditions.Add(condition);
        SelectedConditionIndex = SelectedConditions.Count - 1;
    }

    private async Task EditCondition()
    {
        if (SelectedConditions is null) return;
        if (SelectedConditionIndex < 0 || SelectedConditionIndex >= SelectedConditions.Count) return;

        await ShowConditionEditor(SelectedConditions[SelectedConditionIndex]);
    }

    private void CopyCondition()
    {
        if (SelectedConditions is null) return;
        if (SelectedConditionIndex < 0 || SelectedConditionIndex >= SelectedConditions.Count) return;
        CopiedCondition = SelectedConditions[SelectedConditionIndex];
    }

    private void PasteCondition()
    {
        if (SelectedConditions is null || CopiedCondition is null) return;

        var json = JsonSerializer.Serialize<Condition>(CopiedCondition);
        var clone = JsonSerializer.Deserialize<Condition>(json);
        if (clone is null) return;

        clone.Guid = Guid.NewGuid();
        SelectedConditions.Add(clone);
        SelectedConditionIndex = SelectedConditions.Count - 1;
    }

    private void DeleteCondition()
    {
        if (SelectedConditions is null) return;
        if (SelectedConditionIndex < 0 || SelectedConditionIndex >= SelectedConditions.Count) return;
        SelectedConditions.RemoveAt(SelectedConditionIndex);
    }

    private async Task<ContentDialogResult> ShowConditionEditor(Condition condition)
    {
        var viewModel = new ConditionEditorViewModel(condition, _gameDataService);
        return await _navigationService.ShowConditionEditorPopup(viewModel);
    }

    private static Condition? CreateCondition(string key) => key switch
    {
        "SelfSwitch" => new SelfSwitchCondition(),
        "Switch" => new SwitchCondition(),
        "Variable" => new VariableCondition(),
        "Item" => new ItemCondition(),
        "Actor" => new ActorCondition(),
        _ => null
    };

    private void DoubleTapAction()
    {
        // A double-tap requests inserting the next created action above the tapped row.
        _insertAbove = true;
    }

    private void DeleteAction()
    {
        _insertAbove = false;
        var row = SelectedRow();
        if (row?.Action is null) return;

        var target = CollectionFor(row);
        target.Remove(row.Action);
        RebuildActionRows();
    }

    private void CopyAction()
    {
        _insertAbove = false;
        var row = SelectedRow();
        if (row?.Action is null) return;
        CopiedAction = row.Action;
    }

    private void PasteAction()
    {
        if (SelectedPage is null || CopiedAction is null) return;

        var json = JsonSerializer.Serialize(CopiedAction);
        var clone = JsonSerializer.Deserialize<PageAction>(json);
        if (clone is null) return;

        ReassignGuids(clone);
        InsertAction(clone);
    }

    private async Task AddAction(string key)
    {
        if (SelectedPage is null) return;

        var action = CreateAction(key);
        if (action is null) return;

        var result = await ShowEditorFor(action);
        if (result != ContentDialogResult.Primary) return;

        InsertAction(action);
    }

    private static PageAction? CreateAction(string key) => key switch
    {
        "ShowText" => new ShowTextAction(),
        "ShowChoices" => new ShowChoicesAction(),
        "InputNumber" => new InputNumberAction(),
        "SelectItem" => new SelectItemAction(),
        "Flow" => new FlowAction(),
        "Branch" => new BranchAction(),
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
        "Menu" => new MenuAction(),
        "MenuAccess" => new MenuAccessAction(),
        "Shop" => new ShopAction(),
        "Save" => new SaveAction(),
        "GameOver" => new GameOverAction(),
        "InitiateBattle" => new InitiateBattleAction(),
        _ => null
    };

    private async Task<ContentDialogResult> ShowEditorFor(PageAction action)
    {
        switch (action)
        {
            case GameOverAction:
            case ExitProcessingAction:
                return ContentDialogResult.Primary;
            case BranchAction branch:
                return await ShowBranchEditor(branch);
            case EntityMovementAction movement:
                await ShowMovementRoute(movement);
                return ContentDialogResult.Primary;
            default:
                return await ShowActionEditor(action);
        }
    }

    private async Task<ContentDialogResult> ShowActionEditor(PageAction action)
    {
        var viewModel = new ActionEditorViewModel(action, _gameDataService, _mapEntities, _bgsFiles, _sfxFiles);
        return await _navigationService.ShowActionEditorPopup(viewModel);
    }

    private async Task<ContentDialogResult> ShowBranchEditor(BranchAction branch)
    {
        var viewModel = new BranchActionEditorViewModel(branch, _gameDataService, _mapEntities);
        return await _navigationService.ShowBranchActionEditorPopup(viewModel);
    }

    private async Task AddMovementRoute()
    {
        if (SelectedPage is null) return;

        // the route is edited first and inserted after, so its row is built with the steps it ended up with
        var action = new EntityMovementAction();
        await ShowMovementRoute(action);

        InsertAction(action);
    }

    private async Task EditAction()
    {
        _insertAbove = false;
        var row = SelectedRow();
        if (row?.Action is null) return;

        await ShowEditorFor(row.Action);
        RebuildActionRows();
        SelectActionRow(row.Action);
    }

    private async Task ShowMovementRoute(EntityMovementAction action)
    {
        var viewModel = new MovementRouteEditorViewModel(action, _mapEntities, _gameDataService, _navigationService);
        await _navigationService.ShowMovementRouteEditorPopup(viewModel);
    }

    #endregion

    #region Action rows

    private ActionRow? SelectedRow()
    {
        if (SelectedActionRowIndex < 0 || SelectedActionRowIndex >= ActionRows.Count) return null;
        return ActionRows[SelectedActionRowIndex];
    }

    private ObservableCollection<PageAction> CollectionFor(ActionRow row)
    {
        if (row.ParentBranch is null) return SelectedPage!.Actions;
        return row.InElse ? row.ParentBranch.ElseActions : row.ParentBranch.BranchActions;
    }

    private void InsertAction(PageAction action)
    {
        if (SelectedPage is null) return;

        var row = SelectedRow();
        ObservableCollection<PageAction> target;
        int index;

        if (row is null || row.IsMarker)
        {
            target = SelectedPage.Actions;
            index = target.Count;
        }
        else
        {
            target = CollectionFor(row);
            if (row.Kind == ActionRowKind.Blank || row.Action is null)
            {
                index = target.Count;
            }
            else
            {
                var existing = target.IndexOf(row.Action);
                if (existing < 0)
                {
                    index = target.Count;
                }
                else
                {
                    index = _insertAbove ? existing : existing + 1;
                }
            }
        }

        _insertAbove = false;
        target.Insert(index, action);
        RebuildActionRows();
        SelectActionRow(action);
    }

    // a row was dragged to a new place in the flat list. The action goes wherever the row it now sits above belongs:
    // above that action in its list, at the end of a branch section when it's above that section's blank row (or its
    // Else or End), and at the end of the page when it's last. So dragging a row past a branch's End takes it out of the
    // branch, and dragging it between a branch's rows puts it in. A branch moves with everything inside it. Anything
    // that isn't a real action, or a branch dropped inside itself, goes back where it was
    private void MoveAction(ActionRow row)
    {
        var newIndex = ActionRows.IndexOf(row);
        if (SelectedPage is null || row is not { Kind: ActionRowKind.Normal, Action: { } action } || newIndex < 0)
        {
            RebuildActionRows();
            return;
        }

        var next = newIndex + 1 < ActionRows.Count ? ActionRows[newIndex + 1] : null;
        var (target, before) = DropTarget(next);
        if (action is BranchAction branch && (target == branch.BranchActions || target == branch.ElseActions || AllActions(branch.BranchActions.Concat(branch.ElseActions)).OfType<BranchAction>().Any(x => target == x.BranchActions || target == x.ElseActions)))
        {
            RebuildActionRows();
            SelectActionRow(action);
            return;
        }

        CollectionFor(row).Remove(action);
        var index = before is not null && target.IndexOf(before) is >= 0 and var found ? found : target.Count;
        target.Insert(index, action);
        RebuildActionRows();
        SelectActionRow(action);
    }

    // the list a row dropped above this one goes into, and the action it goes before (none: the end of that list)
    private (ObservableCollection<PageAction> Target, PageAction? Before) DropTarget(ActionRow? next)
    {
        return next switch
        {
            null => (SelectedPage!.Actions, null),
            { Kind: ActionRowKind.Normal, Action: { } action } => (CollectionFor(next), action),
            { Kind: ActionRowKind.Blank } => (CollectionFor(next), null),

            // just above Else is the end of the branch's first section, just above End the end of its last one
            { Kind: ActionRowKind.Else, ParentBranch: { } branch } => (branch.BranchActions, null),
            { Kind: ActionRowKind.End, ParentBranch: { } branch } => (branch.ElseBranch ? branch.ElseActions : branch.BranchActions, null),
            _ => (SelectedPage!.Actions, null)
        };
    }

    private void SelectActionRow(PageAction action)
    {
        for (var i = 0; i < ActionRows.Count; i++)
        {
            if (ActionRows[i].Action == action)
            {
                SelectedActionRowIndex = i;
                return;
            }
        }
    }

    private void RebuildActionRows()
    {
        ActionRows.Clear();
        if (SelectedPage is null) return;

        BuildInto(SelectedPage.Actions, null, false, 0);
        ActionRows.Add(new ActionRow { Kind = ActionRowKind.Blank, Indent = 0 });
        OnPropertyChanged(nameof(ShowsDetonateWarning));
    }

    // every action in the list, including the ones inside branches
    private static IEnumerable<PageAction> AllActions(IEnumerable<PageAction> actions)
    {
        foreach (var action in actions)
        {
            yield return action;
            if (action is not BranchAction branch) continue;

            foreach (var child in AllActions(branch.BranchActions)) yield return child;
            foreach (var child in AllActions(branch.ElseActions)) yield return child;
        }
    }

    private void BuildInto(ObservableCollection<PageAction> list, BranchAction? parent, bool inElse, int indent)
    {
        foreach (var action in list)
        {
            ActionRows.Add(new ActionRow
            {
                Action = action,
                Kind = ActionRowKind.Normal,
                Indent = indent,
                ParentBranch = parent,
                InElse = inElse
            });

            if (action is not BranchAction branch) continue;

            BuildInto(branch.BranchActions, branch, false, indent + 1);
            ActionRows.Add(new ActionRow { Kind = ActionRowKind.Blank, Indent = indent + 1, ParentBranch = branch });

            if (branch.ElseBranch)
            {
                ActionRows.Add(new ActionRow { Kind = ActionRowKind.Else, Indent = indent, ParentBranch = branch });
                BuildInto(branch.ElseActions, branch, true, indent + 1);
                ActionRows.Add(new ActionRow { Kind = ActionRowKind.Blank, Indent = indent + 1, ParentBranch = branch, InElse = true });
            }

            ActionRows.Add(new ActionRow { Kind = ActionRowKind.End, Indent = indent, ParentBranch = branch });
        }
    }

    private static void ReassignGuids(PageAction action)
    {
        action.Guid = Guid.NewGuid();
        if (action is not BranchAction branch) return;

        foreach (var child in branch.BranchActions) ReassignGuids(child);
        foreach (var child in branch.ElseActions) ReassignGuids(child);
    }

    #endregion
}
