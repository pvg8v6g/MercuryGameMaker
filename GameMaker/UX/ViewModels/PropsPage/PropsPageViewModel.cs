using GameLibrary.Utilities;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Windows.Foundation;
using GameLibrary.Commands;
using GameLibrary.Enumerations;
using GameLibrary.Models.Areas;
using GameLibrary.Models.Props;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Graphics;
using GameLibrary.Services.Json;
using GameLibrary.Services.Location;
using MercuryLibrary.Extensions;
using GameLibrary.Utilities.ComponentModels;
using GameMaker.UX.ViewModels.Fields;
using GameMaker.UX.Resources;
using GameMaker.UX.Models.Lights;
using GameLibrary.Models.GameMaps;

namespace GameMaker.UX.ViewModels.PropsPage;

/// <summary>
/// The props catalogue: each prop's picture, its footprint (what blocks movement) and how it sorts with the characters,
/// under a card saying in plain words how it sits on a map, what would look or play wrong, and where it's placed.
/// </summary>
public class PropsPageViewModel(
    IGameDataService gameDataService,
    IJsonService jsonService,
    IGraphicsService graphicsService,
    ILocationService locationService) : BaseViewModel<Prop>(jsonService)
{
    #region Properties

    public IGameDataService GameDataService => gameDataService;

    // the footprint preview is drawn in a square this big
    public int FootprintViewGrid => 144;

    public string? ImageName
    {
        get => SelectedEntity?.ImageName;
        set
        {
            if (SelectedEntity is null || SelectedEntity.ImageName == value) return;
            SelectedEntity.ImageName = value;
            OnPropertyChanged();
            RefreshImage().Forget();
        }
    }

    public double BuryDepth
    {
        get => SelectedEntity?.BuryDepth ?? 0;
        set
        {
            if (SelectedEntity is null || double.IsNaN(value)) return;
            SelectedEntity.BuryDepth = (int) Math.Max(0, value);
            OnPropertyChanged();
            RefreshImage().Forget();
        }
    }

    public double BuryFeather
    {
        get => SelectedEntity?.BuryFeather ?? 0;
        set
        {
            if (SelectedEntity is null || double.IsNaN(value)) return;
            SelectedEntity.BuryFeather = (int) Math.Max(0, value);
            OnPropertyChanged();
            RefreshImage().Forget();
        }
    }

    // an animated prop's picture is a strip of this many frames side by side, 1 is a still picture
    public double Frames
    {
        get => SelectedEntity?.Frames ?? 1;
        set
        {
            if (SelectedEntity is null || double.IsNaN(value)) return;
            SelectedEntity.Frames = (int) Math.Max(1, value);
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsAnimated));
            RefreshImage().Forget();
        }
    }

    // how long each frame shows, in milliseconds
    public double FrameTime
    {
        get => SelectedEntity?.FrameTime ?? 120;
        set
        {
            if (SelectedEntity is null || double.IsNaN(value)) return;
            SelectedEntity.FrameTime = (int) Math.Max(1, value);
            OnPropertyChanged();
            RefreshInsights();
        }
    }

    public bool IsAnimated => SelectedEntity?.Frames > 1;

    // a trough or basin holds water inside its picture
    public object Water
    {
        get => SelectedEntity?.Water ?? PropWater.None;
        set
        {
            if (SelectedEntity is null || value is not PropWater water || SelectedEntity.Water == water) return;
            SelectedEntity.Water = water;
            OnPropertyChanged();
            OnWaterModeChanged();
            RefreshWaterData();
        }
    }

    public bool HoldsWater => SelectedEntity?.Water == PropWater.HoldsWater;

    public bool Floats => SelectedEntity?.Water == PropWater.Floats;

    public bool ShowsWaterPreview => SelectedEntity is { Water: not PropWater.None };

    public bool ShowsWaterModeText => SelectedEntity?.Water is PropWater.StandsInWater or PropWater.Floats;

    // a few words under the water setting saying what the picked one does
    public string WaterModeText => SelectedEntity?.Water switch
    {
        PropWater.StandsInWater => "Posts, rocks, reeds: where its base is in water, the part under the surface is drawn under the water so the water tints it, and it follows the level as the water drains or fills.",
        PropWater.Floats => "Barrels, logs, leaves: it sits in the water down to its draft, bobs a little and sways with the current. Where the water is shallower than that it rests on the bottom.",
        _ => string.Empty
    };

    // how deep a floating prop sits, picture pixels
    public double WaterDraft
    {
        get => SelectedEntity?.WaterDraft ?? 4;
        set
        {
            if (SelectedEntity is null || double.IsNaN(value)) return;
            SelectedEntity.WaterDraft = (int) Math.Max(0, value);
            OnPropertyChanged();
            RefreshWaterPreview().Forget();
        }
    }

    // the prop drawn by the game's canvas with its water
    public PropWaterPreview WaterPreview { get; } = new();

    public double WaterPreviewWidth => PropWaterPreview.Width;

    public double WaterPreviewHeight => PropWaterPreview.Height;

    public double WaterFillPercent
    {
        get => (SelectedEntity?.WaterFill ?? 1.0) * 100.0;
        set
        {
            if (SelectedEntity is null || double.IsNaN(value)) return;
            SelectedEntity.WaterFill = Math.Clamp(value / 100.0, 0.0, 1.0);
            OnPropertyChanged();
            RefreshWaterPreview().Forget();
        }
    }

    public object WaterStyle
    {
        get => SelectedEntity?.WaterStyle ?? WaterStylePreset.ClearRiver;
        set
        {
            if (SelectedEntity is null || value is not WaterStylePreset style || SelectedEntity.WaterStyle == style) return;
            SelectedEntity.WaterStyle = style;
            OnPropertyChanged();
            RefreshWaterPreview().Forget();
        }
    }

    // whether the picture has the water image it needs, in plain words
    public string WaterDataText
    {
        get;
        private set => SetField(ref field, value);
    } = string.Empty;

    // the lights it carries, each one placed by where it shows in the picture
    public LightModel[] Lights
    {
        get;
        private set => SetField(ref field, value);
    } = [];

    public CroppedImage? PropImage
    {
        get;
        private set => SetField(ref field, value);
    }

    public string ImageSizeText
    {
        get;
        private set => SetField(ref field, value);
    } = string.Empty;

    public ObservableCollection<Area> Footprint
    {
        get;
        private set
        {
            field.CollectionChanged -= OnFootprintChanged;
            SetField(ref field, value);
            field.CollectionChanged += OnFootprintChanged;
            RefreshPreview();
        }
    } = [];

    public ObservableCollection<Area> PreviewFootprint { get; } = [];

    public double PreviewScale
    {
        get;
        private set => SetField(ref field, value);
    } = 1.0;

    public double PreviewOffsetX
    {
        get;
        private set => SetField(ref field, value);
    }

    public double PreviewOffsetY
    {
        get;
        private set => SetField(ref field, value);
    }

    protected override ObservableCollection<Prop> EntityCollection => gameDataService.Props;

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

    // common kinds of prop, with a footprint sized to the picture
    public IReadOnlyList<TemplateItem> Templates => field ??=
    [
        Template("Tree", "Characters walk behind its leaves and bump into its trunk.", EngineIcons.Tree, flat: false, width: 0.3, height: 0.08, bury: 4),
        Template("Rock or Bush", "Blocks most of its base. Characters walk behind its top.", EngineIcons.RockOrBush, flat: false, width: 0.75, height: 0.3, bury: 2),
        Template("Building or Wall", "Blocks its whole bottom, so nobody walks into it.", EngineIcons.BuildingOrWall, flat: false, width: 1.0, height: 0.45, bury: 0),
        Template("Flat Decoration", "A rug, a puddle, floor stones: drawn under everyone and walked over.", EngineIcons.FlatDecoration, flat: true, width: 0, height: 0, bury: 0)
    ];

    // the image chooser lists every picture in Graphics\Props
    public string PropsFolderPath => Path.Combine(locationService.GraphicsDirectory!, "Props");

    #endregion

    #region Fields

    private Size? _imageSize;

    private Prop? _watched;

    // the picture as the map draws it (buried, first frame), for the water preview
    private string? _drawnPath;

    #endregion

    #region Commands

    // a starting footprint: a strip across the bottom middle of the picture, about where a trunk or a rock's base is
    public RelayCommand AddBaseFootprintCommand => new(AddBaseFootprint);

    // a torch to start with, at the middle of the picture's top quarter
    public RelayCommand AddLightCommand => field ??= new RelayCommand(AddLight);

    #endregion

    #region Actions

    protected override async Task OnSelectedIndexChanged(int index)
    {
        if (_watched is not null) _watched.PropertyChanged -= OnPropChanged;
        _watched = SelectedEntity;
        if (_watched is not null) _watched.PropertyChanged += OnPropChanged;

        OnPropertyChanged(nameof(ImageName));
        OnPropertyChanged(nameof(BuryDepth));
        OnPropertyChanged(nameof(BuryFeather));
        OnPropertyChanged(nameof(Frames));
        OnPropertyChanged(nameof(FrameTime));
        OnPropertyChanged(nameof(IsAnimated));
        OnPropertyChanged(nameof(Water));
        OnWaterModeChanged();
        OnPropertyChanged(nameof(WaterFillPercent));
        OnPropertyChanged(nameof(WaterStyle));
        OnPropertyChanged(nameof(WaterDraft));
        Footprint = SelectedEntity?.Footprint ?? [];
        RefreshLights();
        await RefreshImage();
    }

    // maps may have placed or removed it since this page was last shown
    protected override Task LoadedAction()
    {
        RefreshInsights();
        return Task.CompletedTask;
    }

    private void OnFootprintChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        RefreshPreview();
        RefreshInsights();
    }

    private void OnPropChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => RefreshInsights();

    private void AddBaseFootprint() => AddBaseFootprint(0.3, 0.08);

    private void AddLight()
    {
        if (SelectedEntity is null) return;

        var frameWidth = (_imageSize?.Width ?? 48) / SelectedEntity.FrameCount();
        var light = new MapLight { X = (int) (frameWidth / 2), Y = (int) ((_imageSize?.Height ?? 48) / 4) };
        LightPresets.Apply(light, LightKind.Torch);
        SelectedEntity.Lights.Add(light);
        RefreshLights();
    }

    private void RemoveLight(LightModel model)
    {
        SelectedEntity?.Lights.Remove(model.Light);
        RefreshLights();
    }

    private void RefreshLights() => Lights = SelectedEntity is null ? [] : [.. SelectedEntity.Lights.Select(x => new LightModel(x, RemoveLight))];

    // a box across the bottom middle of the picture, this share of its width and height
    private void AddBaseFootprint(double widthShare, double heightShare)
    {
        if (SelectedEntity is null || _imageSize is not { } size) return;

        var width = Math.Max(8, (int) (size.Width * widthShare));
        var height = Math.Max(6, (int) (size.Height * heightShare));
        SelectedEntity.Footprint.Add(new Area
        {
            OffsetX = (int) ((size.Width - width) / 2),
            OffsetY = (int) size.Height - height,
            Width = width,
            Height = height
        });
    }

    #endregion

    #region Private Methods

    private TemplateItem Template(string name, string description, string glyph, bool flat, double width, double height, int bury) =>
        new(name, description, glyph, () =>
        {
            if (SelectedEntity is not { } prop) return Task.CompletedTask;

            prop.Flat = flat;
            prop.SortOffset = 0;
            prop.Footprint.Clear();
            if (!flat) AddBaseFootprint(width, height);
            BuryDepth = bury;
            return Task.CompletedTask;
        });

    private void RefreshInsights()
    {
        if (SelectedEntity is not { } prop)
        {
            Summary = string.Empty;
            Problems = [];
            HasProblems = false;
            UsedBy = string.Empty;
            return;
        }

        var parts = new List<string>();
        if (_imageSize is { } size) parts.Add($"A {size.Width:0} by {size.Height:0} pixel picture.");
        if (prop.FrameCount() > 1)
        {
            parts.Add($"It plays {prop.FrameCount()} frames in a loop, {prop.FrameCount() * Math.Max(1, prop.FrameTime) / 1000.0:0.#} seconds round, each placed copy starting somewhere else in it.");
        }

        if (prop.Underwater) parts.Add("Underwater: it lies on the underlayment, under the ground and the water.");
        else if (prop.Flat) parts.Add("Flat: it's drawn under every character and walked over.");
        else
        {
            parts.Add(prop.Footprint.Count == 0
                ? "Nothing on it blocks movement."
                : $"Characters bump into its footprint ({prop.Footprint.Count} {(prop.Footprint.Count == 1 ? "box" : "boxes")}).");
            parts.Add(prop.SortOffset switch
            {
                0 => "They walk in front of it once their feet are below the bottom of its picture.",
                < 0 => $"They walk in front of it once their feet are below a line {-prop.SortOffset} px above the bottom of its picture.",
                _ => $"They walk in front of it once their feet are below a line {prop.SortOffset} px under the bottom of its picture."
            });
        }

        if (prop.BuryDepth > 0) parts.Add($"Its bottom {prop.BuryDepth} px are in the ground.");
        if (prop.Water == PropWater.HoldsWater) parts.Add(prop.WaterFill <= 0 ? "It holds water, but starts empty." : $"It holds water, {prop.WaterFill * 100:0}% full.");
        else if (prop.Water == PropWater.StandsInWater) parts.Add("Where it stands in water, the water covers its lower part.");
        else if (prop.Water == PropWater.Floats) parts.Add($"It floats, {prop.WaterDraft} px deep.");
        Summary = string.Join(" ", parts);

        var problems = new List<string>();
        var image = prop.ImageName.IsNullOrEmpty() ? null : Path.Combine(PropsFolderPath, prop.ImageName!);
        if (image is null) problems.Add("It has no picture, so nothing shows where it's placed. Pick one under Picture.");
        else if (!File.Exists(image)) problems.Add($"Its picture {prop.ImageName} isn't in the Props folder any more. Pick another under Picture.");
        if (!prop.Flat && prop.Footprint.Count == 0 && image is not null) problems.Add("Characters walk straight through it. Draw a footprint, or tick Flat if it lies on the ground.");
        if (prop.Water == PropWater.HoldsWater && image is not null && PropWaterData.Load(PropsFolderPath, prop.ImageName!) is null)
            problems.Add($"It holds water but has no water image, so none shows. Put {Path.GetFileNameWithoutExtension(prop.ImageName)}_water.png and .json in Props\\Data.");
        if (string.IsNullOrWhiteSpace(prop.Name)) problems.Add("It has no name, so it can't be told apart in the map editor's prop list. Name it above.");
        Problems = problems;
        HasProblems = problems.Count > 0;

        var placed = gameDataService.GameMaps.Select(x => (x.Name, count: x.Props.Count(p => p.PropGuid == prop.Guid))).Where(x => x.count > 0).ToArray();
        var total = placed.Sum(x => x.count);
        UsedBy = placed.Length == 0
            ? "It isn't placed on any map yet."
            : $"Placed {total} {(total == 1 ? "time" : "times")}: {string.Join(", ", placed.Select(x => $"{x.Name} ({x.count})"))}.";
    }

    private async Task RefreshImage()
    {
        _imageSize = null;
        _drawnPath = null;
        PropImage = null;
        ImageSizeText = string.Empty;

        var name = SelectedEntity?.ImageName;
        var path = name.IsNullOrEmpty() ? null : Path.Combine(PropsFolderPath, name!);
        if (path is not null && File.Exists(path))
        {
            // an animated prop is sized, previewed and given its footprint by its first frame
            var frames = SelectedEntity!.FrameCount();
            var (stripWidth, height) = await graphicsService.GetImageDimensions(path);
            var width = Math.Floor(stripWidth / frames);
            _imageSize = new Size(width, height);
            ImageSizeText = frames > 1 ? $"{frames} frames of {width:0} x {height:0} px" : $"{width:0} x {height:0} px";
            // shown the way the map draws it, with its bottom buried in the ground
            var drawn = await graphicsService.GetPropImagePath(path, false, SelectedEntity.BuryDepth, SelectedEntity.BuryFeather, frames, firstFrame: true);
            _drawnPath = drawn;
            PropImage = new CroppedImage { ImagePath = drawn, ImageSource = await graphicsService.GetImage(drawn), Rect = new Rect(0, 0, width, height) };
        }

        RefreshWaterData();
        RefreshPreview();
        RefreshInsights();
    }

    private void OnWaterModeChanged()
    {
        OnPropertyChanged(nameof(HoldsWater));
        OnPropertyChanged(nameof(Floats));
        OnPropertyChanged(nameof(ShowsWaterPreview));
        OnPropertyChanged(nameof(WaterModeText));
        OnPropertyChanged(nameof(ShowsWaterModeText));
    }

    // redraws the water preview from the prop as it is now
    private async Task RefreshWaterPreview()
    {
        var prop = SelectedEntity;
        if (prop is null || prop.Water == PropWater.None || _drawnPath is null || _imageSize is not { } size)
        {
            WaterPreview.Show(null, null, 0, 0, null, null, null);
            return;
        }

        var held = prop.Water == PropWater.HoldsWater && !prop.ImageName.IsNullOrEmpty() ? PropWaterData.Load(PropsFolderPath, prop.ImageName!) : null;
        var heldPath = held is null ? null : await graphicsService.GetPropDataPath(held.ImagePath, false, prop.BuryDepth, prop.FrameCount());
        var grass = Path.Combine(locationService.GraphicsDirectory!, "Maps", "grass.png");
        if (SelectedEntity != prop) return;
        WaterPreview.Show(prop, _drawnPath, size.Width, size.Height, heldPath, held, File.Exists(grass) ? grass : null);
    }

    private void RefreshWaterData()
    {
        RefreshWaterPreview().Forget();
        var name = SelectedEntity?.ImageName;
        if (name.IsNullOrEmpty())
        {
            WaterDataText = "Pick its picture first.";
            return;
        }

        var stem = Path.GetFileNameWithoutExtension(name);
        WaterDataText = PropWaterData.Load(PropsFolderPath, name!) is { } water
            ? $"Its water comes from Data\\{stem}_water.png: empty at {water.Floor:0.#} px, full at {water.Spill:0.#} px above its base. Empty is 0%."
            : $"It needs Data\\{stem}_water.png and {stem}_water.json in the Props folder, rendered with the picture. Until then it shows no water.";
        RefreshInsights();
    }

    // fits the picture and every footprint box into the preview square
    private void RefreshPreview()
    {
        PreviewFootprint.Clear();
        foreach (var area in Footprint) PreviewFootprint.Add(area);

        if (_imageSize is not { } size)
        {
            PreviewScale = 1.0;
            PreviewOffsetX = 0.0;
            PreviewOffsetY = 0.0;
            return;
        }

        Area[] boxes = [.. PreviewFootprint, new Area { Width = (int) size.Width, Height = (int) size.Height }];
        var left = boxes.Min(x => x.OffsetX);
        var top = boxes.Min(x => x.OffsetY);
        var fullWidth = boxes.Max(x => x.OffsetX + x.Width) - left;
        var fullHeight = boxes.Max(x => x.OffsetY + x.Height) - top;
        var scale = Math.Min(1.0, FootprintViewGrid / (double) Math.Max(fullWidth, fullHeight));

        PreviewScale = scale;
        PreviewOffsetX = (FootprintViewGrid - fullWidth * scale) / 2.0 - left * scale;
        PreviewOffsetY = (FootprintViewGrid - fullHeight * scale) / 2.0 - top * scale;
    }

    #endregion
}
