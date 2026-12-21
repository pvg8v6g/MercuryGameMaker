using System.Collections.ObjectModel;
using System.Text.Json;
using GameLibrary.Commands;
using GameLibrary.Enumerations;
using GameLibrary.Models;
using GameLibrary.Models.Actions;
using GameLibrary.Models.Movements;
using GameLibrary.Models.Conditions;
using GameLibrary.Models.GameMaps;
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
using GameMaker.UX.ViewModels.ActionLists;
using GameMaker.UX.ViewModels.Popups.ActionEditor;
using GameMaker.UX.ViewModels.Popups.BranchActionEditor;
using GameMaker.UX.ViewModels.Popups.ConditionEditor;
using GameMaker.UX.ViewModels.Popups.DialogueEditor;
using GameMaker.UX.ViewModels.Popups.MovementRouteEditor;
using GameMaker.UX.ViewModels.Popups.RandomLineEditor;
using GameMaker.UX.ViewModels.Popups.SwitchEditor;
using Microsoft.UI.Xaml.Media;
using ContentDialogResult = Microsoft.UI.Xaml.Controls.ContentDialogResult;
using GameLibrary.Utilities.Collections;

namespace GameMaker.UX.ViewModels.Popups.EntityEditor;

public class EntityEditorViewModel : BaseViewModel<Page>
{
    #region Construction

    private readonly IGameDataService _gameDataService;
    private readonly IGraphicsService _graphicsService;
    private const string NoneText = "None";
    private readonly string[] _pathNames;
    private readonly string[] _zoneNames;
    private readonly NamedChoice[] _balloonChoices;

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
        Hitboxes = new HitboxEditorModel(graphicsService);
        _graphicsService = graphicsService;
        Title = $"{kind} Editor";
        NameHeader = $"{kind} Name";
        _gameDataService = gameDataService;
        // the patrol picks from the paths and named areas on the entity's own map, None first
        var map = gameDataService.GameMaps.ById(entity.MapId);
        _pathNames = [NoneText, .. map?.PatrolPaths.Select(x => x.Name).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct() ?? []];
        _zoneNames = [NoneText, .. map?.Areas.Select(x => x.Name).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct() ?? []];
        _balloonChoices = NamedChoice.List(NoneText, gameDataService.BalloonIcons.AsEnumerable().OrderBy(x => x.Id));

        // the page's conditions and actions are edited the same way as a conversation's
        ConditionList = new ConditionListEditor(gameDataService, navigationService);
        ActionList = new ActionListEditor(gameDataService, graphicsService, locationService, navigationService, map);
        ActionList.Changed += () => OnPropertyChanged(nameof(ShowsDetonateWarning));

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

    // the draw order (the game draws an entity at its sort z: below 0 under everyone standing, like a floorboard or a
    // trapdoor, above 0 over them). Not the position's z, which the game uses as the level the entity stands on and works
    // out from the ground under it. Every page shares one so the entity doesn't jump layers when its page changes
    public double EntityZ
    {
        get => Positions.FirstOrDefault()?.SortZ ?? 0;
        set
        {
            if (double.IsNaN(value) || EntityZ == value) return;
            foreach (var position in Positions) position.SortZ = value;
            OnPropertyChanged();
        }
    }

    // a projectile with no Detonate or Hit step in any of its routes never lands its arte
    public bool ShowsDetonateWarning => _isProjectile && !Entity.Pages
        .SelectMany(x => PageActions.All(x.Actions))
        .OfType<EntityMovementAction>()
        .SelectMany(x => x.Route)
        .Any(x => x is DetonateMovement or HitMovement);

    private IEnumerable<PositionModule> Positions => Entity.Pages.SelectMany(x => x.Modules).OfType<PositionModule>();

    public PageTrigger[] Triggers { get; } = Enum.GetValues<PageTrigger>();

    // the animations a page can loop on the entity (Looping Animation)
    public ObservableCollection<GameLibrary.Models.Animations.Animation> Animations => _gameDataService.Animations;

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

    // a light the page's entity carries wherever it goes (a guard's torch), a module the page has or doesn't
    public bool CarriesLight
    {
        get => SelectedPage?.Modules.OfType<LightModule>().Any() == true;
        set
        {
            if (SelectedPage is null || value == CarriesLight) return;
            if (value)
            {
                var module = new LightModule();
                GameLibrary.Utilities.LightPresets.Apply(module.Light, GameLibrary.Enumerations.LightKind.Torch);
                module.Light.Elevation = 0.25;
                SelectedPage.Modules.Add(module);
            }
            else
            {
                foreach (var module in SelectedPage.Modules.OfType<LightModule>().ToArray()) SelectedPage.Modules.Remove(module);
            }

            OnPropertyChanged();
            RefreshCarriedLight();
        }
    }

    // whether this page's character throws shadows (System page, Shadows); a page without a character has none to throw
    public bool CastsShadow
    {
        get => SelectedPage?.Modules.OfType<CharacterImageModule>().FirstOrDefault()?.CastsShadow ?? true;
        set
        {
            if (SelectedPage?.Modules.OfType<CharacterImageModule>().FirstOrDefault() is not { } image || image.CastsShadow == value) return;
            image.CastsShadow = value;
            OnPropertyChanged();
        }
    }

    // the carried light's settings, for the flyout
    public GameMaker.UX.Models.Lights.LightModel? CarriedLight
    {
        get;
        private set => SetField(ref field, value);
    }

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

    // the page's conditions and actions, edited the same way as a conversation's
    public ConditionListEditor ConditionList { get; }

    public ActionListEditor ActionList { get; }

    protected override ObservableCollection<Page> EntityCollection => Entity.Pages;

    #endregion

    #region Relays

    public RelayCommand<SpriteSelectedArgs> SelectCharacterCommand => field ??= new RelayCommand<SpriteSelectedArgs>(SelectCharacter);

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
        ConditionList.Conditions = SelectedPage?.Conditions;
        ActionList.Page = SelectedPage;
        ActionList.Actions = SelectedPage?.Actions;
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
        _ = Hitboxes.Show(hitboxes?.Hitboxes, CharacterName, image?.Index ?? 0, PageDirection);
        OnPropertyChanged(nameof(Collide));
        OnPropertyChanged(nameof(Patrols));
        RefreshPatrol();
        OnPropertyChanged(nameof(Moves));
        OnPropertyChanged(nameof(Movement));
        OnPropertyChanged(nameof(CarriesLight));
        OnPropertyChanged(nameof(CastsShadow));
        RefreshCarriedLight();
    }

    private void RefreshCarriedLight()
    {
        var module = SelectedPage?.Modules.OfType<LightModule>().FirstOrDefault();
        CarriedLight = module is null ? null : new GameMaker.UX.Models.Lights.LightModel(module.Light, _ => CarriesLight = false);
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

    #endregion
}
