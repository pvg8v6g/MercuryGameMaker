using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Text.RegularExpressions;
using Windows.Foundation;
using GameLibrary.Commands;
using GameLibrary.Enumerations;
using GameLibrary.Models.Areas;
using GameLibrary.Models.Fighter;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Graphics;
using GameLibrary.Services.Json;
using GameLibrary.Services.Location;
using GameLibrary.Services.Media;
using GameLibrary.Utilities.ComponentModels;
using GameMaker.Services.Navigation;
using GameMaker.UX.Models.ActorsPage;
using GameMaker.UX.Utilities;
using GameMaker.UX.ViewModels.Fields;
using MercuryLibrary.Extensions;
using Microsoft.UI.Xaml.Media.Imaging;
using GameMaker.UX.Resources;

namespace GameMaker.UX.ViewModels.ActorsPage;

/// <summary>
/// The Actors page. An actor is shown as a card saying who it is when it joins in plain words (with anything that would
/// stop it working), over five tabs: Stats (built from <see cref="ActorFields"/>), Look (its pictures and hitboxes),
/// Equipment, Artes and Dialogue (its faces for the dialogue bust, by name, and its typing voice).
/// </summary>
public partial class ActorsPageViewModel(
    IGameDataService gameDataService,
    IJsonService jsonService,
    IGraphicsService graphicsService,
    ILocationService locationService,
    IMediaService mediaService,
    IAudioService audioService,
    INavigationService navigationService) : BaseViewModel<Fighter>(jsonService)
{
    #region Constants

    // the size the face pictures are decoded at for the Dialogue tab
    private const int FacePictureSize = 112;

    // the pictures a face can be
    private static readonly string[] FaceExtensions = [".png", ".jpg", ".jpeg", ".webp"];

    #endregion

    #region Patterns

    // the portrait guide's file names, rusk_face_6_eyeroll.png: the number orders them and the rest is the name
    [GeneratedRegex(@"_face_(?<number>\d+)_(?<name>.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex FaceFilePattern();

    #endregion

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
        new("Equipment", EngineIcons.Equipment),
        new("Artes", EngineIcons.Artes),
        new("Dialogue", "")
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
            OnPropertyChanged(nameof(ShowsDialogue));
        }
    }

    public bool ShowsStats => SectionIndex == 0;

    public bool ShowsLook => SectionIndex == 1;

    public bool ShowsEquipment => SectionIndex == 2;

    public bool ShowsArtes => SectionIndex == 3;

    public bool ShowsDialogue => SectionIndex == 4;

    // the Dialogue tab: its faces in order, the first being the one a line without a face shows
    public ObservableCollection<ActorFaceModel> Faces { get; } = [];

    public bool HasFaces
    {
        get;
        private set
        {
            if (SetField(ref field, value)) OnPropertyChanged(nameof(HasNoFaces));
        }
    }

    public bool HasNoFaces => !HasFaces;

    public string[] SfxFiles
    {
        get;
        private set => SetField(ref field, value);
    } = [AudioFiles.None];

    // the typing sound, played every few letters while it speaks
    public string Voice
    {
        get => SelectedEntity?.VoiceSfx is { Length: > 0 } voice ? voice : AudioFiles.None;
        set
        {
            // the box sets this again whenever it hears it changed, so only a real change may say so, or the two
            // bounce off each other forever
            if (SelectedEntity is null || value is null) return;
            var voice = value == AudioFiles.None ? null : value;
            if (voice == SelectedEntity.VoiceSfx) return;

            SelectedEntity.VoiceSfx = voice;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasVoice));
        }
    }

    public bool HasVoice => SelectedEntity?.VoiceSfx is { Length: > 0 };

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

    public AsyncRelayCommand AddFacesCommand => new(AddFaces);

    // plays the voice the way a line does: a few blips with a slightly different pitch each
    public AsyncRelayCommand PlayVoiceCommand => new(PlayVoice);

    #endregion

    #region Fields

    private Rect? _spriteBox;

    private bool _watchingGroups;

    // set while the face rows are rebuilt, so the rebuild isn't taken for a drag
    private bool _loadingFaces;

    private readonly Random _random = new();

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

    // picked pictures become faces named after their files; ones outside the game folder are copied into it first
    private async Task AddFaces()
    {
        if (SelectedEntity is not { } actor || locationService.GameDirectory is not { } game) return;

        var picked = await navigationService.PickFiles(FaceExtensions);
        foreach (var path in picked.OrderBy(FaceNumber).ThenBy(x => x, StringComparer.OrdinalIgnoreCase))
        {
            if (GameRelative(path, game, actor) is not { } image) continue;
            if (actor.FaceExpressions.Any(x => string.Equals(x.Image, image, StringComparison.OrdinalIgnoreCase))) continue;

            var face = new FaceExpression { Name = FaceName(path, actor), Image = image };
            actor.FaceExpressions.Add(face);
        }

        RefreshFaces();
        RefreshInsights();
    }

    private void RemoveFace(ActorFaceModel row)
    {
        SelectedEntity?.FaceExpressions.Remove(row.Face);
        Faces.Remove(row);
        RefreshInsights();
    }

    private async Task PlayVoice()
    {
        if (SelectedEntity?.VoiceSfx is not { Length: > 0 } voice) return;

        var settings = gameDataService.GameSettings;
        for (var i = 0; i < 5; i++)
        {
            audioService.PlaySfx(voice, settings.DefaultVolume, settings.DefaultPitch * (0.95 + (_random.NextDouble() * 0.1)));
            await Task.Delay(90);
        }
    }

    // a drag in the list reorders the actor's faces, and the numbers follow
    private void OnFacesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_loadingFaces || SelectedEntity is not { } actor) return;

        var order = Faces.Select(x => x.Face).ToArray();
        if (order.Length != actor.FaceExpressions.Count) return;

        actor.FaceExpressions.Clear();
        foreach (var face in order) actor.FaceExpressions.Add(face);
        Renumber();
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
        RefreshFaces();
        OnPropertyChanged(nameof(Voice));
        OnPropertyChanged(nameof(HasVoice));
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
        SfxFiles = [AudioFiles.None, .. mediaService.GetMediaFiles(Cache.Sfx)];
        OnPropertyChanged(nameof(Voice));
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
        Problems = ActorInsights.Problems(actor, gameDataService, locationService.GameDirectory);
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

    private void RefreshFaces()
    {
        _loadingFaces = true;
        Faces.CollectionChanged -= OnFacesChanged;
        Faces.Clear();

        if (SelectedEntity is { } actor)
        {
            foreach (var face in actor.FaceExpressions) Faces.Add(new ActorFaceModel(face, Picture(face), RemoveFace));
        }

        Renumber();
        Faces.CollectionChanged += OnFacesChanged;
        _loadingFaces = false;
    }

    private void Renumber()
    {
        for (var i = 0; i < Faces.Count; i++) Faces[i].Number = i + 1;
        HasFaces = Faces.Count > 0;
    }

    private BitmapImage? Picture(FaceExpression face)
    {
        if (face.Image is not { Length: > 0 } image || locationService.GameDirectory is not { } game) return null;

        var path = Path.Combine(game, image);
        return File.Exists(path) ? new BitmapImage { DecodePixelWidth = FacePictureSize, UriSource = new Uri(path) } : null;
    }

    // the picture's path inside the game folder, copying it into Graphics\Portraits\<actor> when it's outside
    private string? GameRelative(string path, string game, Fighter actor)
    {
        var full = Path.GetFullPath(path);
        var root = Path.GetFullPath(game).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return full[root.Length..];

        var folder = Path.Combine(locationService.GraphicsDirectory ?? Path.Combine(game, "Graphics"), "Portraits", Safe(actor.Name));
        Directory.CreateDirectory(folder);
        var copy = Path.Combine(folder, Path.GetFileName(full));
        if (!File.Exists(copy)) File.Copy(full, copy);
        return Path.GetFullPath(copy)[root.Length..];
    }

    private static string Safe(string name)
    {
        var safe = string.Concat(name.Select(x => Path.GetInvalidFileNameChars().Contains(x) ? '_' : x)).Trim();
        return safe.Length > 0 ? safe : "Actor";
    }

    // rusk_face_6_eyeroll.png is "eyeroll", anything else is its file name
    private static string FaceName(string path, Fighter actor)
    {
        var file = Path.GetFileNameWithoutExtension(path);
        var name = FaceFilePattern().Match(file) is { Success: true } match ? match.Groups["name"].Value : file;
        if (name.StartsWith(actor.Name + "_", StringComparison.OrdinalIgnoreCase)) name = name[(actor.Name.Length + 1)..];
        return name.Replace('_', ' ').Trim().ToLowerInvariant();
    }

    private static int FaceNumber(string path) =>
        FaceFilePattern().Match(Path.GetFileNameWithoutExtension(path)) is { Success: true } match && int.TryParse(match.Groups["number"].Value, out var number)
            ? number
            : int.MaxValue;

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
