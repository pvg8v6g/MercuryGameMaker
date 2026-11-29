using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Windows.Foundation;
using GameLibrary.Commands;
using GameLibrary.Enumerations;
using GameLibrary.Models.Areas;
using GameLibrary.Models.Fighter;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Graphics;
using GameLibrary.Services.Json;
using GameLibrary.Services.Location;
using GameLibrary.Utilities.ComponentModels;
using GameMaker.UX.Models.ActorsPage;
using GameMaker.UX.ViewModels.Fields;
using MercuryLibrary.Extensions;

namespace GameMaker.UX.ViewModels.ActorsPage;

/// <summary>
/// The Actors page. An actor is shown as a card saying who it is when it joins in plain words (with anything that would
/// stop it working), over four tabs: Stats (built from <see cref="ActorFields"/>), Look (its pictures and hitboxes),
/// Equipment and Artes.
/// </summary>
public partial class ActorsPageViewModel(
    IGameDataService gameDataService,
    IJsonService jsonService,
    IGraphicsService graphicsService,
    ILocationService locationService) : BaseViewModel<Fighter>(jsonService)
{
    #region Properties

    public IGameDataService GameDataService => gameDataService;

    public string CharacterFolderPath => graphicsService.GetCharacterPath();

    public string FaceFolderPath => Path.Combine(locationService.GraphicsDirectory!, "Faces");

    public int HitboxViewGrid => 144;

    // the Stats tab: see ActorFields
    public FieldGroups<Fighter> Effects { get; } = ActorFields.Effects(gameDataService);

    public SectionItem[] Sections { get; } =
    [
        new("Stats", ""),
        new("Look", ""),
        new("Equipment", ""),
        new("Artes", "")
    ];

    public int SectionIndex
    {
        get;
        set
        {
            // switching tabs passes through "nothing picked" (-1), which is ignored so a tab always shows
            if (value < 0) return;

            SetField(ref field, value);
            OnPropertyChanged(nameof(ShowsStats));
            OnPropertyChanged(nameof(ShowsLook));
            OnPropertyChanged(nameof(ShowsEquipment));
            OnPropertyChanged(nameof(ShowsArtes));
        }
    }

    public bool ShowsStats => SectionIndex == 0;

    public bool ShowsLook => SectionIndex == 1;

    public bool ShowsEquipment => SectionIndex == 2;

    public bool ShowsArtes => SectionIndex == 3;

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

    public ObservableCollection<EquipmentSlotModel> FighterEquipmentSlots { get; } = [];

    // the artes the actor learns, by level: at or below its starting level it knows them when you meet it
    public ObservableCollection<ActorArteModel> LevelArtes { get; } = [];

    protected override ObservableCollection<Fighter> EntityCollection => gameDataService.Actors;

    public CroppedImage? AnchorImage
    {
        get;
        private set => SetField(ref field, value);
    }

    /*
     * selected direction of the hitbox viewer - independent of the character direction
     */
    public Direction SelectedDirection
    {
        get;
        set
        {
            SetField(ref field, value);
            _ = RefreshAnchor();
        }
    } = Direction.None;

    public ObservableCollection<Area> SelectedDirectionHitboxes
    {
        get;
        set
        {
            field.CollectionChanged -= OnHitboxesCollectionChanged;
            SetField(ref field, value);
            field.CollectionChanged += OnHitboxesCollectionChanged;
            RefreshHitboxes();
        }
    } = [];

    public ObservableCollection<Area> PreviewsHitboxes { get; } = [];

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

    public string? CharacterName
    {
        get;
        set => SetField(ref field, value);
    }

    /*
     * true index - disregarding direction
     */
    public int CharacterIndex
    {
        get;
        set => SetField(ref field, value);
    }

    #endregion

    #region Commands

    public RelayCommand<SpriteSelectedArgs> SelectSpriteCommand => new(SelectSpriteAction);

    public RelayCommand AddLevelArteCommand => new(AddLevelArteAction);

    #endregion

    #region Fields

    private Rect? _spriteBox;

    private bool _watchingGroups;

    private double SpriteWidth => _spriteBox?.Width * HitboxPreviewScale ?? 0.0;

    private double SpriteHeight => _spriteBox?.Height * HitboxPreviewScale ?? 0.0;

    #endregion

    #region Actions

    private void SelectSpriteAction(SpriteSelectedArgs args)
    {
        if (SelectedEntity is null) return;
        SelectedEntity.CharacterName = args.FileName;
        SelectedEntity.CharacterIndex = args.Index;
        SelectedEntity.CharacterDirection = args.Direction;
        _ = RefreshSprite();
    }

    // a new row at the actor's starting level, so it's known from the start until the level is changed
    private void AddLevelArteAction()
    {
        if (SelectedEntity is null) return;

        var levelArte = new LevelArte { Level = Math.Max(1, SelectedEntity.Level) };
        SelectedEntity.LevelArtes.Add(levelArte);
        LevelArtes.Add(Row(levelArte));
        RefreshInsights();
    }

    private void RemoveLevelArte(ActorArteModel row)
    {
        SelectedEntity?.LevelArtes.Remove(row.LevelArte);
        LevelArtes.Remove(row);
        RefreshInsights();
    }

    private async Task RefreshSprite()
    {
        await RefreshAnchor();
        CharacterName = SelectedEntity?.CharacterName;
        if (SelectedEntity is null || CharacterName.IsNullOrEmpty())
        {
            _spriteBox = null;
            RefreshHitboxes();
            return;
        }

        _spriteBox = (await graphicsService.GetCharacter(SelectedEntity.CharacterName!, SelectedEntity.CharacterIndex, SelectedDirection)).Rect;
        LinkHitboxes(SelectedDirection);
    }

    protected override async Task OnSelectedIndexChanged(int selectedIndex)
    {
        if (!_watchingGroups)
        {
            Effects.Changed += RefreshInsights;
            _watchingGroups = true;
        }

        Effects.Bind(SelectedEntity);
        RefreshInsights();
        RefreshEquipment();
        RefreshLevelArtes();
        SelectedDirection = Direction.None;
        await RefreshAnchor();

        CharacterName = SelectedEntity?.CharacterName;
        if (SelectedEntity is null || CharacterName.IsNullOrEmpty())
        {
            _spriteBox = null;
            SelectedDirectionHitboxes = [];
            CharacterIndex = 1;
            return;
        }

        _spriteBox = (await graphicsService.GetCharacter(SelectedEntity.CharacterName!, SelectedEntity.CharacterIndex, SelectedDirection)).Rect;
        LinkHitboxes(SelectedDirection);
        CharacterIndex = graphicsService.GetCharacterIndexFromDirection(
            SelectedEntity.CharacterName!,
            SelectedEntity.CharacterIndex,
            SelectedEntity.CharacterDirection);
    }

    // equipment or artes picked on other pages, or renamed, show again
    protected override Task LoadedAction()
    {
        RefreshInsights();
        return Task.CompletedTask;
    }

    private void OnHitboxesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        RefreshHitboxes();
        RefreshInsights();
    }

    #endregion

    #region Private Methods

    private async Task RefreshAnchor()
    {
        if (SelectedEntity is null || SelectedEntity.CharacterName.IsNullOrEmpty())
        {
            AnchorImage = null;
            return;
        }

        var direction = SelectedDirection is Direction.None ? Direction.Down : SelectedDirection;
        var image = await graphicsService.GetCharacter(SelectedEntity!.CharacterName!, SelectedEntity.CharacterIndex, direction);
        AnchorImage = image.ImageSource is null ? null : image;
    }

    private void RefreshInsights()
    {
        if (SelectedEntity is not { } actor)
        {
            Summary = string.Empty;
            Problems = [];
            HasProblems = false;
            return;
        }

        Summary = ActorInsights.Describe(actor, gameDataService);
        Problems = ActorInsights.Problems(actor, gameDataService);
        HasProblems = Problems.Count > 0;
    }

    private void RefreshEquipment()
    {
        FighterEquipmentSlots.Clear();

        if (SelectedEntity is null) return;

        foreach (var kvp in SelectedEntity.Equipment)
        {
            var filtered = GameDataService.Equipment
                .Where(e => e.EquipmentLocation == kvp.Value.Location)
                .ToArray();
            FighterEquipmentSlots.Add(new EquipmentSlotModel(kvp.Key, kvp.Value, filtered));
        }
    }

    // listed by level, the order the actor learns them in
    private void RefreshLevelArtes()
    {
        LevelArtes.Clear();

        if (SelectedEntity is null) return;
        foreach (var levelArte in Enumerable.OrderBy(SelectedEntity.LevelArtes, x => x.Level)) LevelArtes.Add(Row(levelArte));
    }

    private ActorArteModel Row(LevelArte levelArte) => new(levelArte, GameDataService.Artes, RemoveLevelArte);

    private void LinkHitboxes(Direction direction)
    {
        if (SelectedEntity is null)
        {
            SelectedDirectionHitboxes = [];
        }
        else
        {
            SelectedEntity.Hitboxes.TryAdd(direction, []);
            SelectedDirectionHitboxes = SelectedEntity.Hitboxes[direction];
        }
    }

    private void RefreshHitboxes()
    {
        PreviewsHitboxes.Clear();
        CalculateSpriteDefaultOffset();

        if (SelectedEntity is null || SelectedEntity.CharacterName.IsNullOrEmpty()) return;
        Area[] hitboxes = [];
        if (SelectedDirection is not Direction.None) hitboxes = [..SelectedEntity.Hitboxes.GetValueOrDefault(SelectedDirection, [])];
        hitboxes = [..hitboxes, ..SelectedEntity.Hitboxes.GetValueOrDefault(Direction.None, [])];
        if (hitboxes.Length == 0)
        {
            HitboxPreviewScale = 1.0;
            CalculateSpriteDefaultOffset();
            return;
        }

        foreach (var area in hitboxes)
        {
            PreviewsHitboxes.Add(area);
        }

        if (_spriteBox is null)
        {
            HitboxPreviewOffsetX = 0.0;
            HitboxPreviewOffsetY = 0.0;
            HitboxPreviewScale = 1.0;
            return;
        }

        var characterSprite = new Area { OffsetX = 0, OffsetY = 0, Width = (int) SpriteWidth, Height = (int) SpriteHeight };
        Area[] previews = [..PreviewsHitboxes, characterSprite];
        var left = previews.Select(x => x.OffsetX).Min();
        var right = previews.Select(x => x.OffsetX + x.Width).Max();
        var top = previews.Select(x => x.OffsetY).Min();
        var bottom = previews.Select(x => x.OffsetY + x.Height).Max();

        var fullWidth = right - left;
        var fullHeight = bottom - top;
        var max = Math.Max(fullWidth, fullHeight);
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
    }

    // reset offset to center
    private void CalculateSpriteDefaultOffset()
    {
        if (SelectedEntity is null || SelectedEntity.CharacterName.IsNullOrEmpty() || _spriteBox is null)
        {
            HitboxPreviewOffsetX = 0.0;
            HitboxPreviewOffsetY = 0.0;
            return;
        }

        HitboxPreviewOffsetX = (HitboxViewGrid - SpriteWidth) / 2.0;
        HitboxPreviewOffsetY = (HitboxViewGrid - SpriteHeight) / 2.0;
    }

    #endregion
}
