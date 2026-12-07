using System.Collections.ObjectModel;
using Windows.Foundation;
using GameLibrary.Enumerations;
using GameLibrary.Models;
using GameLibrary.Models.Actions;
using GameLibrary.Models.Areas;
using GameLibrary.Models.Fighter;
using GameLibrary.Models.GameMaps;
using GameLibrary.Models.Modules;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Graphics;
using GameLibrary.Utilities;
using GameLibrary.Utilities.Collections;
using GameLibrary.Utilities.ComponentModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using MercuryLibrary.WinUI3Components;

namespace GameMaker.UX.Models.MapSpot;

/// <summary>
/// The transfer's map drawn small with the player's feet (their first hitbox) following the pointer: a click puts
/// the transfer exactly where the ghost is. The ghost snaps to the grid (a tile, half a tile, a character step or any
/// pixel) and, near an entity's hitbox, to its edges, so "just under the door" lands without counting pixels.
/// X and Y are the top left of the feet, the same spot the engine puts them on.
/// </summary>
public partial class MapSpotPreview : PropertyChangedUpdater
{
    #region Constants

    // map pixels from an entity's edge that the ghost locks onto it
    private const double EdgePull = 12;

    #endregion

    #region Fields

    private readonly EntityTransferAction _action;
    private readonly IGameDataService _gameDataService;
    private readonly IGraphicsService _graphicsService;
    private readonly string _graphicsDirectory;
    private readonly GameMap? _homeMap;

    // the feet's top left inside the leader's sprite
    private Point _feetInSprite;

    // the boxes the ghost locks onto, map pixels
    private Rect[] _edges = [];

    private int _loads;

    #endregion

    public MapSpotPreview(EntityTransferAction action, IGameDataService gameDataService, IGraphicsService graphicsService, string graphicsDirectory, GameMap? homeMap)
    {
        _action = action;
        _gameDataService = gameDataService;
        _graphicsService = graphicsService;
        _graphicsDirectory = graphicsDirectory;
        _homeMap = homeMap;
        _action.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(EntityTransferAction.X) or nameof(EntityTransferAction.Y)) RaiseSpot();
            if (e.PropertyName is nameof(EntityTransferAction.Direction)) Reload();
        };
    }

    #region Properties

    public SpotSnap[] SnapChoices { get; } = Enum.GetValues<SpotSnap>();

    public SpotSnap Snap
    {
        get;
        set => SetField(ref field, value);
    } = SpotSnap.Half;

    public bool SnapToEdges
    {
        get;
        set => SetField(ref field, value);
    } = true;

    public double Width
    {
        get;
        private set => SetField(ref field, value);
    }

    public double Height
    {
        get;
        private set => SetField(ref field, value);
    }

    // the map's images under the characters, then over them
    public ObservableCollection<SpotPicture> Below { get; } = [];

    public ObservableCollection<SpotPicture> Above { get; } = [];

    public ObservableCollection<SpotSprite> Sprites { get; } = [];

    public ObservableCollection<SpotBox> Boxes { get; } = [];

    public double FeetWidth
    {
        get;
        private set => SetField(ref field, value);
    } = 48;

    public double FeetHeight
    {
        get;
        private set => SetField(ref field, value);
    } = 48;

    public CroppedImage? Leader
    {
        get;
        private set => SetField(ref field, value);
    }

    // the transfer's spot: the feet box and the leader standing on it
    public Thickness SpotMargin => new(_action.X, _action.Y, 0, 0);

    public Thickness SpotSpriteMargin => new(_action.X - _feetInSprite.X, _action.Y - _feetInSprite.Y, 0, 0);

    public string SpotText => Describe(_action.X, _action.Y);

    // the ghost under the pointer
    public bool IsGhostShown
    {
        get;
        private set
        {
            SetField(ref field, value);
            OnPropertyChanged(nameof(GhostVisibility));
        }
    }

    public Visibility GhostVisibility => IsGhostShown ? Visibility.Visible : Visibility.Collapsed;

    public Point Ghost
    {
        get;
        private set
        {
            SetField(ref field, value);
            OnPropertyChanged(nameof(GhostMargin));
            OnPropertyChanged(nameof(GhostSpriteMargin));
            OnPropertyChanged(nameof(GhostText));
        }
    }

    public Thickness GhostMargin => new(Ghost.X, Ghost.Y, 0, 0);

    public Thickness GhostSpriteMargin => new(Ghost.X - _feetInSprite.X, Ghost.Y - _feetInSprite.Y, 0, 0);

    public string GhostText => IsGhostShown ? Describe((int) Ghost.X, (int) Ghost.Y) : "Click the map to put the player's feet there";

    private int TileSize => Math.Max(1, _gameDataService.GridSize);

    #endregion

    #region Methods

    // the transfer's map (none picked: the map the entity is on) and the leader as they'll arrive
    public async Task Load()
    {
        var load = ++_loads;
        var map = _action.MapId is { } id ? _gameDataService.GameMaps.ById(id) : _homeMap;
        Below.Clear();
        Above.Clear();
        Sprites.Clear();
        Boxes.Clear();
        _edges = [];
        if (map is null) return;

        Width = map.Width * TileSize;
        Height = map.Height * TileSize;

        foreach (var type in Enum.GetValues<MapLayerType>().OrderBy(x => MapLayer.Defaults(x).Z))
        {
            if (type is MapLayerType.Still or MapLayerType.Light) continue;
            var path = new MapLayer(type).ImagePath(_graphicsDirectory, map.Id);
            if (!File.Exists(path)) continue;

            var picture = new SpotPicture(await _graphicsService.GetImage(path));
            if (load != _loads) return;
            (MapLayer.Defaults(type).Z < 0 ? Below : Above).Add(picture);
        }

        foreach (var entity in map.Entities) await AddEntity(entity);
        if (load != _loads) return;
        _edges = [.. Boxes.Select(x => new Rect(x.X, x.Y, x.Width, x.Height))];

        await LoadLeader();
        RaiseSpot();
    }

    public void Reload() => Load().Forget();

    public void Hover(Point pointer)
    {
        Ghost = Place(pointer);
        IsGhostShown = true;
    }

    public void Leave()
    {
        IsGhostShown = false;
        OnPropertyChanged(nameof(GhostText));
    }

    public void Pick(Point pointer)
    {
        var spot = Place(pointer);
        _action.X = (int) Math.Round(spot.X);
        _action.Y = (int) Math.Round(spot.Y);
    }

    #endregion

    #region Private Methods

    // the pointer holds the middle of the feet; the grid snaps their top left, an entity's edge close by wins
    private Point Place(Point pointer)
    {
        var rawX = pointer.X - (FeetWidth / 2);
        var rawY = pointer.Y - (FeetHeight / 2);
        var step = Snap switch
        {
            SpotSnap.Tile => TileSize,
            SpotSnap.Half => Math.Max(1, TileSize / 2),
            SpotSnap.Step => Math.Max(1, _gameDataService.StepSize),
            _ => 1
        };
        var x = Math.Round(rawX / step) * step;
        var y = Math.Round(rawY / step) * step;

        if (SnapToEdges)
        {
            if (Pull(rawX, _edges.Where(b => Near(rawY, FeetHeight, b.Y, b.Height)).SelectMany(b => new[] { b.X - FeetWidth, b.X + b.Width, b.X, b.X + ((b.Width - FeetWidth) / 2) })) is { } edgeX) x = edgeX;
            if (Pull(rawY, _edges.Where(b => Near(rawX, FeetWidth, b.X, b.Width)).SelectMany(b => new[] { b.Y - FeetHeight, b.Y + b.Height, b.Y, b.Y + b.Height - FeetHeight })) is { } edgeY) y = edgeY;
        }

        x = Math.Clamp(Math.Round(x), 0, Math.Max(0, Width - FeetWidth));
        y = Math.Clamp(Math.Round(y), 0, Math.Max(0, Height - FeetHeight));
        return new Point(x, y);
    }

    // the closest edge within reach
    private static double? Pull(double raw, IEnumerable<double> edges)
    {
        double? best = null;
        foreach (var edge in edges)
        {
            if (Math.Abs(edge - raw) <= EdgePull && (best is null || Math.Abs(edge - raw) < Math.Abs(best.Value - raw))) best = edge;
        }

        return best;
    }

    // the feet's span (start, size) is beside or across the box's span, with the pull to spare
    private static bool Near(double start, double size, double boxStart, double boxSize)
    {
        return start + size >= boxStart - EdgePull && start <= boxStart + boxSize + EdgePull;
    }

    // its sprite standing on its spot the way the engine places it, and its hitboxes
    private async Task AddEntity(Entity entity)
    {
        var page = Enumerable.OrderBy(entity.Pages, x => x.Id).FirstOrDefault();
        if (page?.Modules.OfType<PositionModule>().FirstOrDefault() is not { } position) return;

        var tile = TileSize;
        var (frameWidth, frameHeight) = (tile * 1.0, tile * 1.0);
        if (page.Modules.OfType<CharacterImageModule>().FirstOrDefault() is { ImageName: { Length: > 0 } name } image)
        {
            try
            {
                var sprite = await _graphicsService.GetCharacter(name, image.Index, (Direction) (Math.Max(0, (int) position.Direction) % 4));
                if (sprite.Rect is { } rect)
                {
                    (frameWidth, frameHeight) = (rect.Width, rect.Height);
                    Sprites.Add(new SpotSprite(sprite, position.X + ((tile - frameWidth) / 2), position.Y + tile - frameHeight));
                }
            }
            catch
            {
                // a missing sheet: only its hitboxes show
            }
        }

        var left = position.X + ((tile - frameWidth) / 2);
        var top = position.Y + tile - frameHeight;
        if (page.Modules.OfType<EntityHitboxModule>().FirstOrDefault() is not { } hitboxes) return;
        foreach (var area in Areas(hitboxes.Hitboxes, position.Direction))
        {
            Boxes.Add(new SpotBox(left + area.OffsetX, top + area.OffsetY, area.Width, area.Height));
        }
    }

    // the party's leader at the start (the first actor without a party), facing the way the transfer turns them
    private async Task LoadLeader()
    {
        var start = _gameDataService.GameStart.Party.Select(x => _gameDataService.Actors.FirstOrDefault(a => a.Guid == x)).OfType<Fighter>().FirstOrDefault();
        var leader = start ?? _gameDataService.Actors.MinBy(x => x.Id);
        var facing = _action.Direction is Direction.None ? Direction.Down : _action.Direction;

        Leader = null;
        var (frameWidth, frameHeight) = (TileSize * 1.0, TileSize * 1.0);
        if (leader is { CharacterName: { Length: > 0 } name })
        {
            try
            {
                Leader = await _graphicsService.GetCharacter(name, leader.CharacterIndex, facing);
                if (Leader.Rect is { } rect) (frameWidth, frameHeight) = (rect.Width, rect.Height);
            }
            catch
            {
                Leader = null;
            }
        }

        // an actor without hitboxes takes up the tile at its feet, like the engine gives it
        var feet = leader is null ? null : Areas(leader.Hitboxes, facing).FirstOrDefault();
        _feetInSprite = feet is null ? new Point(0, frameHeight - TileSize) : new Point(feet.OffsetX, feet.OffsetY);
        FeetWidth = feet?.Width ?? TileSize;
        FeetHeight = feet?.Height ?? TileSize;
    }

    private static IEnumerable<Area> Areas(Dictionary<Direction, ObservableCollection<Area>> hitboxes, Direction direction)
    {
        var none = hitboxes.GetValueOrDefault(Direction.None) ?? [];
        var facing = (Direction) (Math.Max(0, (int) direction) % 4);
        return none.Concat(hitboxes.GetValueOrDefault(facing) ?? []);
    }

    private void RaiseSpot()
    {
        OnPropertyChanged(nameof(SpotMargin));
        OnPropertyChanged(nameof(SpotSpriteMargin));
        OnPropertyChanged(nameof(SpotText));
        OnPropertyChanged(nameof(GhostSpriteMargin));
    }

    // "Tile 7 + 24, 8  (360, 384 px)"
    private string Describe(int x, int y)
    {
        return $"Tile {Part(x)}, {Part(y)}  ({x}, {y} px)";

        string Part(int pixels)
        {
            var tile = (int) Math.Floor(pixels / (double) TileSize);
            var rest = pixels - (tile * TileSize);
            return rest == 0 ? $"{tile}" : $"{tile} + {rest}";
        }
    }

    #endregion
}

// how the ghost snaps: a whole tile, half a tile, a character step (4 px on a 48 grid) or any pixel
public enum SpotSnap
{
    Tile,
    Half,
    Step,
    Pixel
}

// one of the map's images
public class SpotPicture(ImageSource source)
{
    public ImageSource Source { get; } = source;
}

// an entity's sprite where it stands
public class SpotSprite(CroppedImage image, double x, double y)
{
    public CroppedImage Image { get; } = image;

    public Thickness Margin { get; } = new(x, y, 0, 0);
}

// an entity's hitbox, drawn as an outline and locked onto by the ghost
public class SpotBox(double x, double y, double width, double height)
{
    public double X { get; } = x;

    public double Y { get; } = y;

    public double Width { get; } = width;

    public double Height { get; } = height;

    public Thickness Margin { get; } = new(x, y, 0, 0);
}
