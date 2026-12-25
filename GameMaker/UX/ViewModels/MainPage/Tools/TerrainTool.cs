using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Foundation;
using GameLibrary.Commands;
using GameLibrary.Enumerations;
using GameLibrary.Models.GameMaps;
using GameLibrary.Utilities;
using GameMaker.Services.Maps;
using GameMaker.Services.Navigation;
using GameMaker.UX.Utilities;
using MercuryLibrary.ImageComponents;
using MercuryLibrary.WinUI3Components;
using Microsoft.UI.Xaml.Media.Imaging;

namespace GameMaker.UX.ViewModels.MainPage.Tools;

/// <summary>
/// Terrain mode: paints the map's high and low ground and its cliffs. Drag to paint; the rock is drawn when the button is
/// let go. What's painted is the ground as seen from straight above, so raised ground shows further up the map than where
/// it was painted: its wall stands on the painted edge.
/// </summary>
public partial class TerrainTool(MainPageViewModel editor, ITerrainService terrainService, INavigationService navigationService) : PropertyChangedUpdater, IMapTool
{
    #region Constants

    private const string NoPatches = "None";

    private const int UndoLimit = 50;

    // cliffs only go up
    private const double LowestCliff = 0.1;

    // map pixels a slope needs for each level it climbs. Much steeper and it's drawn as rock, which nobody can walk on
    private const double SlopeLength = 384;

    // the old cliffs stay up this long, so the map never flashes while the new ones load
    private const int SwapDelay = 400;

    #endregion

    #region Fields

    private readonly List<Painted> _undo = [];
    private readonly List<Painted> _redo = [];

    // cliffs being swapped out
    private readonly HashSet<string> _leaving = [];

    private GameMap? _map;
    private string? _shown;
    private Painted? _before;
    private ushort? _paint;
    private byte? _paintRock;
    private Point _last;
    private Point _start;
    private Point _cursor;
    private bool _inside;
    private double _step = 1;
    private double _cliffHeight = 2.5;

    #endregion

    #region Properties

    public TerrainBrush[] Brushes { get; } = Enum.GetValues<TerrainBrush>();

    public TerrainBrush Brush
    {
        get;
        set
        {
            SetField(ref field, value);
            OnPropertyChanged(nameof(Height));
            OnPropertyChanged(nameof(HasHeight));
            OnPropertyChanged(nameof(IsGround));
        }
    } = TerrainBrush.Ground;

    // in levels: where a stroke puts the ground (see AddsHeight), or how tall the cliffs it paints are. Each keeps its own
    public double Height
    {
        get => Brush == TerrainBrush.Cliffs ? _cliffHeight : _step;
        set
        {
            // an emptied box is not a number: it goes back to what it was
            if (!double.IsNaN(value))
            {
                var height = Math.Round(value, 2);
                if (Brush == TerrainBrush.Cliffs) _cliffHeight = Math.Max(LowestCliff, height);
                else _step = height;
            }

            OnPropertyChanged(nameof(Height));
        }
    }

    public bool HasHeight => Brush is TerrainBrush.Ground or TerrainBrush.Cliffs;

    public bool IsGround => Brush == TerrainBrush.Ground;

    // whether the ground goes up or down by the height from where the stroke starts, instead of to the height itself
    public bool AddsHeight
    {
        get;
        set => SetField(ref field, value);
    }

    // across, in map pixels
    public double BrushSize
    {
        get;
        set
        {
            SetField(ref field, Math.Max(MapTerrain.CellSize, value));
            MoveBrush();
        }
    } = 144;

    public double BrushX => _cursor.X - (BrushSize / 2);

    public double BrushY => _cursor.Y - (BrushSize / 2);

    public bool IsBrushShown => editor.IsTerrainMode && _inside && !IsBlocked;

    public string[] Rocks
    {
        get;
        private set => SetField(ref field, value);
    } = [];

    public string[] PatchChoices
    {
        get;
        private set => SetField(ref field, value);
    } = [NoPatches];

    // the rock the brush paints with. What's painted already keeps its own
    public string? Rock
    {
        get;
        set
        {
            // the list pushes null while its items are swapped
            if (value is null || field == value) return;
            SetField(ref field, value);
            OnPropertyChanged(nameof(RockText));
        }
    }

    public string? Patches
    {
        get;
        set
        {
            if (value is null || field == value) return;
            SetField(ref field, value);
        }
    }

    public string RockText => $"Rock: {Rock}";

    private string PatchesName => Patches is null or NoPatches ? string.Empty : Patches;

    // whether the cliffs and walls stop walking, for the shown map or the next one painted
    public bool StopsWalking
    {
        get;
        set
        {
            SetField(ref field, value);
            if (_map?.Terrain is { } terrain) terrain.StopsWalking = value;
        }
    } = true;

    // the painting itself, shown over the map: high ground blue, low ground purple, cliffs orange
    public WriteableBitmap? PaintingImage
    {
        get;
        private set => SetField(ref field, value);
    }

    public bool ShowPainting
    {
        get;
        set
        {
            SetField(ref field, value);
            OnPropertyChanged(nameof(IsPaintingShown));
        }
    } = true;

    public bool IsPaintingShown => editor.IsTerrainMode && ShowPainting;

    // this map's cliffs or heights came with its art, painting would replace them
    public bool IsBlocked
    {
        get;
        private set
        {
            SetField(ref field, value);
            OnPropertyChanged(nameof(IsReady));
        }
    }

    public bool IsReady => !IsBlocked;

    public bool IsDrawing
    {
        get;
        private set => SetField(ref field, value);
    }

    public int SnapSize => MapTerrain.CellSize;

    public bool CanPaste => false;

    #endregion

    #region Commands

    public RelayCommand UndoCommand => field ??= new RelayCommand(() => Step(_undo, _redo), () => editor.IsTerrainMode && _undo.Count > 0 && _before is null);

    public RelayCommand RedoCommand => field ??= new RelayCommand(() => Step(_redo, _undo), () => editor.IsTerrainMode && _redo.Count > 0 && _before is null);

    public RelayCommand RockEverywhereCommand => field ??= new RelayCommand(RockEverywhere, () => _map?.Terrain is { IsBlank: false } && _before is null && !IsBlocked);

    public RelayCommand NewRocksCommand => field ??= new RelayCommand(NewRocks, () => _map?.Terrain is { IsBlank: false });

    #endregion

    #region Loading

    public void Load(GameMap? map)
    {
        if (map != _map)
        {
            _undo.Clear();
            _redo.Clear();
            _leaving.Clear();
            _before = null;
        }

        _map = map;
        _shown = map is null ? null : terrainService.Drawing(map)?.CliffsPath ?? new MapLayer(MapLayerType.Cliffs).ImagePath(editor.GraphicsDirectory, map.Id);
        IsBlocked = map is not null && terrainService.HasOwnArt(map);

        // only when they changed: new lists would clear what's picked
        var rocks = terrainService.RockTextures();
        if (!rocks.SequenceEqual(Rocks))
        {
            Rocks = rocks;
            PatchChoices = [NoPatches, .. rocks];
            OnPropertyChanged(nameof(Rock));
            OnPropertyChanged(nameof(Patches));
        }

        if (map?.Terrain is { } terrain)
        {
            terrain.Fit(editor.MapPixelWidth, editor.MapPixelHeight);
            Rock ??= terrain.Rock;
            Patches ??= terrain.Patches.Length == 0 ? NoPatches : terrain.Patches;
            StopsWalking = terrain.StopsWalking;
        }
        else
        {
            StopsWalking = true;
            Rock ??= Rocks.FirstOrDefault(x => x == "rock") ?? Rocks.FirstOrDefault();
            Patches ??= Rocks.Contains("mossy") ? "mossy" : NoPatches;
        }

        ShowCells();
        RefreshCommands();
        if (map is not null && terrainService.NeedsDrawing(map)) _ = Draw();
    }

    // the map's size changed: the painting is cut or carried on as flat ground, and drawn again
    public void Resize()
    {
        Load(_map);
        if (_map?.Terrain is { IsBlank: false } && !IsBlocked) _ = Draw();
    }

    public void OnModeChanged()
    {
        OnPropertyChanged(nameof(IsPaintingShown));
        OnPropertyChanged(nameof(IsBrushShown));
        RefreshCommands();
    }

    #endregion

    #region Scene

    // whether the cliffs are drawn from here instead of from the picture saved with the map
    public bool HasDrawing(GameMap map) => terrainService.Drawing(map) is not null;

    public SceneHeights? Heights(GameMap map) => terrainService.Drawing(map)?.Heights;

    // the cliffs as drawn last, with the ones they replace under them until they've loaded
    public void AddTo(MapScene scene, MapLayer layer)
    {
        if (_map is null || terrainService.Drawing(_map) is not { } drawing) return;

        foreach (var path in _leaving) scene.AddImage(layer, path);
        if (drawing.CliffsPath is { } cliffs) scene.AddImage(layer, cliffs);
    }

    #endregion

    #region Input

    public void Pressed(Point world, bool leftButton)
    {
        if (!leftButton || IsBlocked || _map is not { } map) return;

        var terrain = map.Terrain ??= new MapTerrain
        {
            Seed = map.Guid.GetHashCode() & int.MaxValue,
            Rock = Rock ?? string.Empty,
            Patches = PatchesName,
            StopsWalking = StopsWalking
        };
        terrain.Fit(editor.MapPixelWidth, editor.MapPixelHeight);

        var here = CellAt(terrain, world);
        _paint = Brush switch
        {
            TerrainBrush.Ground => MapTerrain.CellFor(AddsHeight ? MapTerrain.LevelOf(here) + Height : Height),
            TerrainBrush.SameLevel => here,
            TerrainBrush.Cliffs => MapTerrain.CliffFor(Height),
            TerrainBrush.Rock => null,
            _ => MapTerrain.Ground
        };

        // a new edge erased into a hill keeps the hill's rock
        _paintRock = Brush == TerrainBrush.Erase ? null : terrain.RockFor(Rock ?? string.Empty, PatchesName);
        _before = Copy(terrain);
        _last = world;
        _start = world;
        if (Brush != TerrainBrush.Slope) Stamp(terrain, world);
        ShowCells();
        RefreshCommands();
    }

    public void Moved(Point world, bool inside)
    {
        _cursor = world;
        _inside = inside;
        MoveBrush();
        if (_before is null || _map?.Terrain is not { } terrain) return;

        // a slope follows the cursor until the button is let go
        if (Brush == TerrainBrush.Slope)
        {
            _last = world;
            terrain.Cells = (ushort[]) _before.Cells.Clone();
            terrain.RockCells = (byte[]) _before.Rocks.Clone();
            terrain.Slope(_start.X, _start.Y, LevelBefore(terrain, _start), world.X, world.Y, LevelBefore(terrain, world), BrushSize, _paintRock ?? 0);
            ShowCells();
            return;
        }

        // every spot on the way, so a quick stroke has no gaps
        var distance = Math.Sqrt(Math.Pow(world.X - _last.X, 2) + Math.Pow(world.Y - _last.Y, 2));
        var steps = Math.Max(1, (int) Math.Ceiling(distance / Math.Max(MapTerrain.CellSize, BrushSize / 8)));
        for (var i = 1; i <= steps; i++) Stamp(terrain, new Point(_last.X + ((world.X - _last.X) * i / steps), _last.Y + ((world.Y - _last.Y) * i / steps)));
        _last = world;
        ShowCells();
    }

    public void Released()
    {
        if (_before is not { } before) return;

        _before = null;
        if (_map?.Terrain is { } terrain && (!terrain.Cells.AsSpan().SequenceEqual(before.Cells) || !terrain.RockCells.AsSpan().SequenceEqual(before.Rocks))) Changed(before);
        ShowCells();
        RefreshCommands();
    }

    public Task DoubleTapped(Point world) => Task.CompletedTask;

    public string CursorText(Point world)
    {
        if (_map?.Terrain is not { } terrain || terrain.Cells.Length == 0) return "Level 0";

        if (_before is not null && Brush == TerrainBrush.Slope) return SlopeText(terrain, world);

        var cell = CellAt(terrain, world);
        if (cell == MapTerrain.Ground) return "Level 0";

        var rock = terrain.RockAt(terrain.RockCells[IndexAt(terrain, world)]).Rock;
        if (MapTerrain.IsCliff(cell)) return MapTerrain.CliffHeight(cell) is > 0 and var tall ? $"Cliffs, {tall:0.##} levels tall, {rock}" : $"Cliffs, {rock}";
        return $"Level {MapTerrain.LevelOf(cell):0.##}, {rock}";
    }

    public bool Delete() => false;

    public bool Copy() => false;

    public bool Paste(Point world) => false;

    public void Nudge(int dx, int dy, bool big)
    {
    }

    #endregion

    #region Private Methods

    private void Stamp(MapTerrain terrain, Point center) => terrain.Dab(center.X, center.Y, BrushSize / 2, _paint, _paintRock);

    private static Painted Copy(MapTerrain terrain) => new((ushort[]) terrain.Cells.Clone(), (byte[]) terrain.RockCells.Clone());

    private void Changed(Painted before)
    {
        _undo.Add(before);
        if (_undo.Count > UndoLimit) _undo.RemoveAt(0);
        _redo.Clear();
        _ = Draw();
    }

    // the level at a point before this stroke
    private double LevelBefore(MapTerrain terrain, Point world) => MapTerrain.LevelOf(_before!.Cells[IndexAt(terrain, world)]);

    private string SlopeText(MapTerrain terrain, Point world)
    {
        var from = LevelBefore(terrain, _start);
        var to = LevelBefore(terrain, world);
        var length = Math.Sqrt(Math.Pow(world.X - _start.X, 2) + Math.Pow(world.Y - _start.Y, 2));
        var needed = Math.Abs(to - from) * SlopeLength;
        var text = $"Slope from level {from:0.##} to {to:0.##}, {length / editor.TileSize:0.#} tiles long";
        return length < needed ? $"{text}. Too steep to walk, make it {Math.Ceiling(needed / editor.TileSize):0} tiles or longer" : text;
    }

    private static ushort CellAt(MapTerrain terrain, Point world) => terrain.Cells[IndexAt(terrain, world)];

    private static int IndexAt(MapTerrain terrain, Point world)
    {
        var x = Math.Clamp((int) (world.X / MapTerrain.CellSize), 0, terrain.Columns - 1);
        var y = Math.Clamp((int) (world.Y / MapTerrain.CellSize), 0, terrain.Rows - 1);
        return (y * terrain.Columns) + x;
    }

    // undo and redo: the painting now goes on one pile and the last of the other comes back
    private void Step(List<Painted> from, List<Painted> to)
    {
        if (_map?.Terrain is not { } terrain || from.Count == 0) return;

        to.Add(new Painted(terrain.Cells, terrain.RockCells));
        var (cells, rocks) = from[^1];
        from.RemoveAt(from.Count - 1);

        // a painting from before the map changed size doesn't fit any more
        if (cells.Length == terrain.Cells.Length) (terrain.Cells, terrain.RockCells) = (cells, rocks);
        ShowCells();
        RefreshCommands();
        _ = Draw();
    }

    // every cliff and wall on the map gets the picked rock
    private void RockEverywhere()
    {
        if (_map?.Terrain is not { } terrain || _before is not null) return;

        var before = Copy(terrain);
        Array.Fill(terrain.RockCells, terrain.RockFor(Rock ?? string.Empty, PatchesName));
        if (!terrain.RockCells.AsSpan().SequenceEqual(before.Rocks)) Changed(before);
        RefreshCommands();
    }

    private void NewRocks()
    {
        if (_map?.Terrain is not { } terrain) return;

        terrain.Seed = Random.Shared.Next();
        _ = Draw();
    }

    private async Task Draw()
    {
        if (_map is not { } map || IsBlocked) return;

        IsDrawing = true;
        try
        {
            if (!await terrainService.Draw(map) || map != _map) return;

            var old = _shown;
            _shown = terrainService.Drawing(map)?.CliffsPath;
            if (old is not null && old != _shown) _leaving.Add(old);
            editor.RebuildScene();
            RefreshCommands();
            if (old is not null && old != _shown) await Leave(old);
        }
        catch (Exception exception)
        {
            await navigationService.ShowMessage("The terrain couldn't be drawn", exception.Message);
        }
        finally
        {
            IsDrawing = false;
        }
    }

    private async Task Leave(string path)
    {
        await Task.Delay(SwapDelay);
        if (_leaving.Remove(path)) editor.Scene.Remove(path);
    }

    private void MoveBrush()
    {
        OnPropertyChanged(nameof(BrushX));
        OnPropertyChanged(nameof(BrushY));
        OnPropertyChanged(nameof(IsBrushShown));
    }

    private void RefreshCommands()
    {
        UndoCommand.RaiseCanExecuteChanged();
        RedoCommand.RaiseCanExecuteChanged();
        NewRocksCommand.RaiseCanExecuteChanged();
        RockEverywhereCommand.RaiseCanExecuteChanged();
    }

    // one pixel for each cell (blue, green, red, alpha, with the alpha multiplied in), stretched over the map
    private void ShowCells()
    {
        if (_map?.Terrain is not { Cells.Length: > 0 } terrain)
        {
            PaintingImage = null;
            return;
        }

        var image = PaintingImage is { } kept && kept.PixelWidth == terrain.Columns && kept.PixelHeight == terrain.Rows
            ? kept
            : new WriteableBitmap(terrain.Columns, terrain.Rows);
        var pixels = new byte[terrain.Cells.Length * 4];
        for (var i = 0; i < terrain.Cells.Length; i++)
        {
            // where a stroke of the Rock brush is going, in yellow until the rock is drawn
            var marked = Brush == TerrainBrush.Rock && _before is { } before && terrain.RockCells[i] != before.Rocks[i];
            var cell = terrain.Cells[i];
            if (cell == MapTerrain.Ground && !marked) continue;

            var level = MapTerrain.LevelOf(cell);
            var (red, green, blue) = marked ? (250, 210, 60) : MapTerrain.IsCliff(cell) ? (240, 120, 30) : level > 0 ? (40, 150, 255) : (150, 60, 220);
            var alpha = MapTerrain.IsCliff(cell) ? 0.4 : Math.Min(0.6, 0.2 + (Math.Abs(level) * 0.1));
            pixels[i * 4] = (byte) (blue * alpha);
            pixels[(i * 4) + 1] = (byte) (green * alpha);
            pixels[(i * 4) + 2] = (byte) (red * alpha);
            pixels[(i * 4) + 3] = (byte) (255 * alpha);
        }

        using (var stream = image.PixelBuffer.AsStream()) stream.Write(pixels);
        image.Invalidate();
        PaintingImage = image;
    }

    #endregion

    // the ground and its rocks as they were, to go back to
    private sealed record Painted(ushort[] Cells, byte[] Rocks);
}
