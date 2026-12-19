using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using GameLibrary.Enumerations;
using GameLibrary.Commands;
using GameLibrary.Models;
using GameLibrary.Models.Areas;
using GameLibrary.Models.Artes;
using GameLibrary.Models.Fighter;
using GameLibrary.Models.Troops;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Graphics;
using GameLibrary.Services.Location;
using GameLibrary.Services.Json;
using GameLibrary.Utilities.Calculations;
using GameLibrary.Utilities.ComponentModels;
using GameMaker.Services.Navigation;
using GameMaker.Services.Testing;
using GameMaker.UX.Components.GridArea;
using GameMaker.UX.ViewModels.Fields;
using GameMaker.UX.ViewModels.Popups.EntityEditor;
using GameMaker.UX.Resources;

namespace GameMaker.UX.ViewModels.ArtesPage;

/// <summary>
/// The Artes page. An arte is shown as a card saying what it does in plain words (with anything that would stop it
/// working), then four tabs: Effects (Casting and the effects the arte is built from, added and removed like blocks),
/// Area &amp; Look (hitboxes and animations), Projectiles and AI. The Effects and AI tabs are built from
/// <see cref="ArteFields"/>; a new arte, or one that does nothing yet, offers templates to start from. Test in Battle
/// plays it in the engine against a troop of dummies (see GameEngine.Services.Start.ArteTest).
/// </summary>
public class ArtesPageViewModel(
    IGameDataService gameDataService,
    IJsonService jsonService,
    IGraphicsService graphicsService,
    ILocationService locationService,
    INavigationService navigationService,
    ITestLaunchService testLaunchService)
    : BaseViewModel<Arte>(jsonService)
{
    #region Constants

    private const int EffectsTab = 0;
    private const int LookTab = 1;
    private const int ProjectilesTab = 2;
    private const int AiTab = 3;

    #endregion

    #region Properties

    public IGameDataService GameDataService => gameDataService;

    #region Editor

    // the Casting group and the effects, and the AI group: see ArteFields
    public FieldGroups<Arte> Effects { get; } = ArteFields.Effects(gameDataService);

    public FieldGroups<Arte> Ai { get; } = ArteFields.Ai();

    public SectionItem[] Sections { get; } =
    [
        new("Effects", EngineIcons.Artes),
        new("Area & Look", ""),
        new("Projectiles", EngineIcons.Projectile),
        new("AI", "")
    ];

    public int SectionIndex
    {
        get;
        set
        {
            // switching tabs passes through "nothing picked" (-1), which is ignored so a tab always shows
            if (value < 0) return;

            SetField(ref field, value);
            OnPropertyChanged(nameof(ShowsEffects));
            OnPropertyChanged(nameof(ShowsLook));
            OnPropertyChanged(nameof(ShowsProjectiles));
            OnPropertyChanged(nameof(ShowsAi));
        }
    }

    public bool ShowsEffects => SectionIndex == EffectsTab;

    public bool ShowsLook => SectionIndex == LookTab;

    public bool ShowsProjectiles => SectionIndex == ProjectilesTab;

    public bool ShowsAi => SectionIndex == AiTab;

    public TemplateItem[] Templates => field ??= [.. ArteTemplates.All.Select(x => new TemplateItem(x.Name, x.Description, x.Glyph, () => ApplyTemplate(x)))];

    #endregion

    #region Insights

    // what it does, in a sentence or two
    public string Summary
    {
        get;
        private set => SetField(ref field, value);
    } = string.Empty;

    public IReadOnlyList<string> Problems
    {
        get;
        private set => SetField(ref field, value);
    } = [];

    public bool HasProblems
    {
        get;
        private set => SetField(ref field, value);
    }

    public string UsedBy
    {
        get;
        private set => SetField(ref field, value);
    } = string.Empty;

    // an arte that does nothing yet (a new one) shows the templates in its Effects tab, not just behind a button
    public bool ShowsTemplateGallery
    {
        get;
        private set => SetField(ref field, value);
    }

    #endregion

    #region Area and look

    // the preview fighter, the hitboxes and the caster animation for the picked direction, as the game shows them
    public ArteAnimationPreviewViewModel AnimationPreview { get; } = new(gameDataService, graphicsService);

    private int HitboxViewGrid => 144;

    private int AnchorBoxSize => 48;

    public ObservableCollection<Area> PreviewsHitboxes { get; } = [];

    // the ways an arte that turns with its user can have its own hitboxes drawn for
    public Direction[] HitboxDirections { get; } = [Direction.Down, Direction.Left, Direction.Right, Direction.Up];

    public Direction HitboxDirection
    {
        get;
        set
        {
            SetField(ref field, value);
            OnPropertyChanged(nameof(HitboxDirectionIndex));
            LinkHitboxes();
            OnPropertyChanged(nameof(SelectedAnimationPlacement));
            _ = RefreshPreviewImage();
        }
    } = Direction.Down;

    // HitboxDirection by its place in HitboxDirections, for the direction radio buttons. Switching buttons passes
    // through "nothing picked" (-1, or a null SelectedItem, which crashes a binding to an enum), and that's ignored so
    // the direction stays until the new one is picked
    public int HitboxDirectionIndex
    {
        get => Array.IndexOf(HitboxDirections, HitboxDirection);
        set
        {
            if (value >= 0 && value < HitboxDirections.Length) HitboxDirection = HitboxDirections[value];
        }
    }

    // where the one animation goes for the picked direction, when the arte moves and rotates one animation
    public ArteAnimationPlacement? SelectedAnimationPlacement => SelectedEntity?.AnimationFor(ShownDirection);

    public bool ShowsAnimationPlacement => SelectedEntity is { DirectionRotate: true, DirectionAnimations: DirectionAnimations.MoveAndRotate };

    // a line under the turning mode saying what it does, so the choice reads without a tooltip
    public string DirectionAnimationsHint => SelectedEntity?.DirectionAnimations == DirectionAnimations.MoveAndRotate
        ? "One animation, moved and turned for each way the user faces. Set it for each direction under Placement."
        : "A separate animation for each way the user faces: the picked one faces down, the next one by Id faces left, then right, then up.";

    // the direction picker only shows for an arte that turns with its user, the others only have the down hitboxes
    public bool ShowsHitboxDirections => SelectedEntity?.DirectionRotate == true;

    private Direction ShownDirection => ShowsHitboxDirections ? HitboxDirection : Direction.Down;

    // the hitboxes being drawn: the ones for the picked direction
    public ObservableCollection<Area>? SelectedDirectionHitboxes
    {
        get;
        private set => SetField(ref field, value);
    }

    // a fighter shown standing on the anchor in the hitbox picker, facing the picked direction, with their own
    // hitbox outlined, so the arte's hitboxes can be drawn over a real body. Only for the editor, never saved
    public Fighter[] PreviewFighters => [.. gameDataService.Actors, .. gameDataService.Enemies];

    public Fighter? PreviewFighter
    {
        get;
        set
        {
            SetField(ref field, value);
            PreviewFighterHitboxes = value?.Hitboxes.GetValueOrDefault(Direction.None);
            _ = RefreshPreviewImage();
        }
    }

    public CroppedImage? PreviewImage
    {
        get;
        private set => SetField(ref field, value);
    }

    public ObservableCollection<Area>? PreviewFighterHitboxes
    {
        get;
        private set => SetField(ref field, value);
    }

    public ObservableCollection<GridLine> PreviewGridLines { get; } = [];

    public double HitboxPreviewScale
    {
        get;
        private set => SetField(ref field, value);
    } = 1.0;

    public double HitboxPreviewOffsetX
    {
        get;
        private set => SetField(ref field, value);
    }

    public double HitboxPreviewOffsetY
    {
        get;
        private set => SetField(ref field, value);
    }

    #endregion

    protected override ObservableCollection<Arte> EntityCollection => gameDataService.Artes;

    public int SelectedProjectileIndex
    {
        get;
        set => SetField(ref field, value);
    } = -1;

    public Entity? CopiedProjectile
    {
        get;
        private set => SetField(ref field, value);
    }

    #endregion

    #region Hitbox relays

    // gives every other direction that has no hitboxes yet the down hitboxes turned to face it (what the game would do
    // anyway), as a starting point to adjust. Directions that already have hitboxes are left alone
    public RelayCommand FillFromDownCommand => new(() =>
    {
        if (SelectedEntity is not { } arte) return;

        foreach (var direction in HitboxDirections.Where(x => x != Direction.Down))
        {
            var hitboxes = arte.HitboxesFor(direction);
            if (hitboxes.Count > 0) continue;

            foreach (var box in arte.Hitboxes) hitboxes.Add(Arte.TurnedFromDown(box, direction, AnchorBoxSize));
        }

        RefreshHitboxes();
    });

    // removes the hitboxes of every direction, including ones the direction picker isn't showing
    public RelayCommand ClearHitboxesCommand => new(() =>
    {
        if (SelectedEntity is not { } arte) return;

        foreach (var direction in HitboxDirections) arte.HitboxesFor(direction).Clear();
        RefreshHitboxes();
    });

    #endregion

    #region Projectile relays

    public AsyncRelayCommand<string?> NewProjectileCommand => new(NewProjectile);

    public RelayCommand CopyProjectileCommand => new(CopyProjectile);

    public RelayCommand PasteProjectileCommand => new(PasteProjectile);

    public RelayCommand DeleteProjectileCommand => new(DeleteProjectile);

    public AsyncRelayCommand EditProjectileCommand => new(EditProjectile);

    #endregion

    #region Test in battle

    // the troops a test can be fought against: ones with enemies and a battle map
    public IReadOnlyList<Troop> TestTroops
    {
        get;
        private set => SetField(ref field, value);
    } = [];

    // whose enemies stand in as the dummies, kept from arte to arte
    public Troop? TestTroop
    {
        get;
        set
        {
            SetField(ref field, value);
            RefreshTest();
        }
    }

    // who uses it in the test, and at what level
    public string TestNote
    {
        get;
        private set => SetField(ref field, value);
    } = string.Empty;

    // shared with the map editor's Test button
    public bool TestFullScreen
    {
        get => locationService.Configuration?.TestFullScreen ?? false;
        set
        {
            if (locationService.Configuration is not { } configuration || configuration.TestFullScreen == value) return;
            configuration.TestFullScreen = value;
            locationService.SaveConfiguration();
            OnPropertyChanged();
        }
    }

    public AsyncRelayCommand TestCommand => field ??= new AsyncRelayCommand(Test);

    #endregion

    #region Actions

    protected override Task OnSelectedIndexChanged(int index)
    {
        if (_watchingGroups is false)
        {
            Effects.Changed += RefreshInsights;
            Ai.Changed += RefreshInsights;
            _watchingGroups = true;
        }

        Effects.Bind(SelectedEntity);
        Ai.Bind(SelectedEntity);
        WatchArte();
        LinkHitboxes();
        SelectedProjectileIndex = -1;
        PreviewFighter ??= PreviewFighters.FirstOrDefault();
        _ = RefreshPreviewImage();
        RefreshInsights();
        RefreshUsedBy();
        RefreshTest();
        return Task.CompletedTask;
    }

    // other pages may have started or stopped using this arte since it was last shown
    protected override Task LoadedAction()
    {
        RefreshInsights();
        RefreshUsedBy();
        RefreshTestTroops();
        OnPropertyChanged(nameof(TestFullScreen));
        return Task.CompletedTask;
    }

    private async Task Test()
    {
        if (SelectedEntity is not { } arte || TestTroop is not { } troop || Tester(arte) is not { } tester || !testLaunchService.CanLaunch) return;

        await testLaunchService.LaunchArteTest(arte.Guid, troop.Guid, tester.actor.Guid, !TestFullScreen);
    }

    private void OnArtePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(Arte.DirectionAnimations))
        {
            OnPropertyChanged(nameof(ShowsAnimationPlacement));
            OnPropertyChanged(nameof(DirectionAnimationsHint));
        }
        if (e.PropertyName is nameof(Arte.DirectionAnimations) or nameof(Arte.CasterAnimation)) RefreshAnimationPreview();
        if (e.PropertyName != nameof(Arte.DirectionRotate)) return;

        // turning Rotate With the User on or off shows or hides the direction picker
        OnPropertyChanged(nameof(ShowsHitboxDirections));
        OnPropertyChanged(nameof(ShowsAnimationPlacement));
        OnPropertyChanged(nameof(SelectedAnimationPlacement));
        LinkHitboxes();
        _ = RefreshPreviewImage();
    }

    // sets the picked arte up as the template's kind of arte. Its name, icon, description, animations and projectiles
    // stay; a template that fires a projectile makes one and opens it
    private async Task ApplyTemplate(ArteTemplate template)
    {
        if (SelectedEntity is not { } arte) return;

        Effects.ResetAll(arte);
        ArteTemplates.ClearBasics(arte);
        template.Apply(arte);
        foreach (var key in template.Opens) Effects.Open(arte, key);

        Effects.Refresh();
        Ai.Refresh();
        LinkHitboxes();
        SectionIndex = EffectsTab;

        if (!template.FiresProjectile || arte.Projectiles.Count > 0) return;

        SectionIndex = ProjectilesTab;
        await NewProjectile(template.Name);
    }

    private async Task NewProjectile(string? name = null)
    {
        if (SelectedEntity is null) return;

        var projectiles = SelectedEntity.Projectiles;
        var newObject = new Entity
        {
            Id = Calculations.GetNextId([.. projectiles.Select(x => x.Id)]),
            Name = name ?? "New Projectile"
        };

        var index = projectiles.AddSorted(newObject, x => x.Id);
        SelectedProjectileIndex = index;

        await EditProjectile();
    }

    private void CopyProjectile()
    {
        if (SelectedEntity is null) return;
        if (SelectedProjectileIndex < 0 || SelectedProjectileIndex >= SelectedEntity.Projectiles.Count) return;
        CopiedProjectile = SelectedEntity.Projectiles[SelectedProjectileIndex];
    }

    private void PasteProjectile()
    {
        if (SelectedEntity is null || CopiedProjectile is null) return;

        var clone = JsonService.Clone(CopiedProjectile);
        if (clone is null) return;

        clone.Guid = Guid.NewGuid();
        clone.Id = Calculations.GetNextId([.. SelectedEntity.Projectiles.Select(x => x.Id)]);

        var index = SelectedEntity.Projectiles.AddSorted(clone, x => x.Id);
        SelectedProjectileIndex = index;
        RefreshInsights();
    }

    private void DeleteProjectile()
    {
        if (SelectedEntity is null) return;

        var index = SelectedProjectileIndex;
        if (index < 0 || index >= SelectedEntity.Projectiles.Count) return;

        SelectedEntity.Projectiles.RemoveAt(index);

        if (SelectedEntity.Projectiles.Count == 0)
        {
            SelectedProjectileIndex = -1;
        }
        else if (index >= SelectedEntity.Projectiles.Count)
        {
            SelectedProjectileIndex = SelectedEntity.Projectiles.Count - 1;
        }
        else
        {
            SelectedProjectileIndex = index;
        }

        RefreshInsights();
    }

    private async Task EditProjectile()
    {
        if (SelectedEntity is null) return;
        if (SelectedProjectileIndex < 0 || SelectedProjectileIndex >= SelectedEntity.Projectiles.Count) return;

        var projectile = SelectedEntity.Projectiles[SelectedProjectileIndex];
        var popupViewModel = new EntityEditorViewModel(projectile, gameDataService, JsonService, graphicsService, locationService, navigationService, "Projectile");
        await navigationService.ShowEntityEditorPopup(popupViewModel);
        RefreshInsights();
    }

    private void OnHitboxesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        RefreshHitboxes();
        RefreshInsights();
    }

    #endregion

    #region Private methods

    // troops come and go on the Troops page; the picked one stays picked while it can still be fought
    private void RefreshTestTroops()
    {
        TestTroops = gameDataService.Troops
            .Where(x => x.Enemies.Count > 0 && gameDataService.GameMaps.Any(map => map.Guid == x.BattleMapId && !map.FolderOnly))
            .ToArray();
        if (TestTroop is null || !TestTroops.Contains(TestTroop)) TestTroop = TestTroops.FirstOrDefault();
        else RefreshTest();
    }

    private void RefreshTest()
    {
        var tester = SelectedEntity is { } arte ? Tester(arte) : null;
        TestNote = !testLaunchService.CanLaunch ? "The game engine isn't next to the editor, so nothing can be tested. Build the engine first."
            : SelectedEntity is null ? string.Empty
            : TestTroops.Count == 0 ? "There's no troop to test against yet. Make one with enemies and a battle map on the Troops page."
            : tester is not { } who ? "There are no actors to test it with. Make one on the Actors page."
            : $"{who.actor.Name} uses it at level {who.level}{(who.knows ? "" : ", although no actor learns it yet")}. It's on key 1. Mana doesn't count, so it works even if it costs more than they have, and every cooldown is a quarter of a second. " +
              "Everyone else stands still, and nobody falls: a fighter whose Life runs out is back to full. F9 ends the battle.";
    }

    // the first actor that learns it, at the level it learns it (or its own, if higher); an arte no actor learns is
    // tried by the game start's leader
    private (Fighter actor, int level, bool knows)? Tester(Arte arte)
    {
        foreach (var actor in gameDataService.Actors)
        {
            var levels = actor.LevelArtes.Where(x => x.ArteGuid == arte.Guid).Select(x => x.Level).ToArray();
            if (levels.Length > 0) return (actor, Math.Max(actor.Level, levels.Min()), true);
            if (actor.Artes.Contains(arte.Guid)) return (actor, actor.Level, true);
        }

        var leader = gameDataService.GameStart.Party.Select(x => gameDataService.Actors.FirstOrDefault(actor => actor.Guid == x)).OfType<Fighter>().FirstOrDefault()
                     ?? gameDataService.Actors.FirstOrDefault();
        return leader is null ? null : (leader, leader.Level, false);
    }

    private void RefreshInsights()
    {
        if (SelectedEntity is not { } arte)
        {
            Summary = string.Empty;
            Problems = [];
            HasProblems = false;
            ShowsTemplateGallery = false;
            return;
        }

        Summary = ArteInsights.Describe(arte, gameDataService);
        Problems = ArteInsights.Problems(arte, gameDataService);
        HasProblems = Problems.Count > 0;
        ShowsTemplateGallery = Effects.IsBare && arte.Projectiles.Count == 0 && arte.Hitboxes.Count == 0;
    }

    // who uses it only changes on other pages (and in other artes' projectiles), so it's read when the arte is picked
    // or the page is shown, not on every edit
    private void RefreshUsedBy()
    {
        UsedBy = SelectedEntity is { } arte ? ArteInsights.UsedBy(arte, gameDataService) : string.Empty;
    }

    private void WatchArte()
    {
        if (_watchedArte is not null)
        {
            _watchedArte.PropertyChanged -= OnArtePropertyChanged;
            foreach (var placement in Placements(_watchedArte)) placement.PropertyChanged -= OnPlacementChanged;
        }

        _watchedArte = SelectedEntity;
        if (_watchedArte is not null)
        {
            _watchedArte.PropertyChanged += OnArtePropertyChanged;
            foreach (var placement in Placements(_watchedArte)) placement.PropertyChanged += OnPlacementChanged;
        }

        OnPropertyChanged(nameof(ShowsHitboxDirections));
        OnPropertyChanged(nameof(ShowsAnimationPlacement));
        OnPropertyChanged(nameof(SelectedAnimationPlacement));
        OnPropertyChanged(nameof(DirectionAnimationsHint));
    }

    private void LinkHitboxes()
    {
        if (_trackedHitboxes is not null) _trackedHitboxes.CollectionChanged -= OnHitboxesCollectionChanged;
        _trackedHitboxes = SelectedEntity?.HitboxesFor(ShownDirection);
        if (_trackedHitboxes is not null) _trackedHitboxes.CollectionChanged += OnHitboxesCollectionChanged;
        SelectedDirectionHitboxes = _trackedHitboxes;
        RefreshHitboxes();
    }

    private IEnumerable<ArteAnimationPlacement> Placements(Arte arte) => HitboxDirections.Select(arte.AnimationFor);

    // moving, turning or mirroring the animation shows straight away in the preview
    private void OnPlacementChanged(object? sender, PropertyChangedEventArgs e) => RefreshAnimationPreview();

    private void RefreshAnimationPreview()
    {
        _ = AnimationPreview.Rebuild(SelectedEntity, ShownDirection, PreviewImage, PreviewFighterHitboxes);
    }

    // the preview fighter's picture, facing the way being drawn
    private async Task RefreshPreviewImage()
    {
        if (PreviewFighter is not { CharacterName: { Length: > 0 } name } fighter)
        {
            PreviewImage = null;
            RefreshHitboxes();
            return;
        }

        var image = await graphicsService.GetCharacter(name, fighter.CharacterIndex, ShownDirection);
        PreviewImage = image.ImageSource is null ? null : image;
        RefreshHitboxes();
    }

    private void RefreshHitboxes()
    {
        RefreshAnimationPreview();
        PreviewsHitboxes.Clear();
        HitboxPreviewScale = 1.0;
        HitboxPreviewOffsetX = 0.0;
        HitboxPreviewOffsetY = 0.0;

        if (SelectedEntity is null)
        {
            RefreshGridLines();
            return;
        }

        foreach (var area in SelectedEntity.HitboxesFor(ShownDirection))
        {
            PreviewsHitboxes.Add(area);
        }

        var characterSprite = new Area { OffsetX = 0, OffsetY = 0, Width = AnchorBoxSize, Height = AnchorBoxSize };

        // the preview fighter stands on the anchor tile: feet on it, the picture rising above it, centred
        Area[] standing = PreviewImage?.Rect is { } rect
            ? [new Area { OffsetX = (int) Math.Round((AnchorBoxSize - rect.Width) / 2.0), OffsetY = (int) Math.Round(AnchorBoxSize - rect.Height), Width = (int) rect.Width, Height = (int) rect.Height }]
            : [];

        // include the full anchor box (0,0)-(AnchorBoxSize,AnchorBoxSize) so the caster marker always stays visible
        Area[] previews = [.. PreviewsHitboxes, characterSprite, .. standing];
        var left = previews.Select(x => x.OffsetX).Min();
        var right = previews.Select(x => x.OffsetX + x.Width).Max();
        var top = previews.Select(x => x.OffsetY).Min();
        var bottom = previews.Select(x => x.OffsetY + x.Height).Max();

        var fullWidth = right - left;
        var fullHeight = bottom - top;
        var max = Math.Max(fullWidth, fullHeight);


        // with no hitboxes, keep the anchor centered instead of pinned to the top-left
        if (max <= 0)
        {
            HitboxPreviewScale = 1.0;
            HitboxPreviewOffsetX = (HitboxViewGrid - AnchorBoxSize) / 2.0;
            HitboxPreviewOffsetY = (HitboxViewGrid - AnchorBoxSize) / 2.0;
            RefreshGridLines();
            return;
        }

        var scale = HitboxViewGrid / (double) max;
        if (scale > 1.0)
        {
            HitboxPreviewOffsetX = (HitboxViewGrid - fullWidth) / 2.0 - left;
            HitboxPreviewOffsetY = (HitboxViewGrid - fullHeight) / 2.0 - top;
            HitboxPreviewScale = 1.0;
        }
        else
        {
            HitboxPreviewOffsetX = (HitboxViewGrid - fullWidth * scale) / 2.0 - left * scale;
            HitboxPreviewOffsetY = (HitboxViewGrid - fullHeight * scale) / 2.0 - top * scale;
            HitboxPreviewScale = scale;
        }

        RefreshGridLines();
    }

    private void RefreshGridLines()
    {
        PreviewGridLines.Clear();

        var scale = HitboxPreviewScale;
        if (scale <= 0) return;

        // grid lines are computed directly in preview (screen) coordinates so they always cover the whole preview
        var step = AnchorBoxSize * scale;
        if (step <= 0) return;

        var size = (double) HitboxViewGrid;

        // phase so a grid line falls exactly on the caster origin (content 0,0 -> screen offset)
        var startX = HitboxPreviewOffsetX % step;
        if (startX > 0) startX -= step;
        for (var x = startX; x <= size; x += step)
        {
            PreviewGridLines.Add(new GridLine(x, 0, x, size));
        }

        var startY = HitboxPreviewOffsetY % step;
        if (startY > 0) startY -= step;
        for (var y = startY; y <= size; y += step)
        {
            PreviewGridLines.Add(new GridLine(0, y, size, y));
        }
    }

    #endregion

    #region Fields

    private ObservableCollection<Area>? _trackedHitboxes;
    private Arte? _watchedArte;
    private bool _watchingGroups;

    #endregion
}
