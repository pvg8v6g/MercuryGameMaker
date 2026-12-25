using System.Collections.Concurrent;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using GameLibrary.Enumerations;
using GameLibrary.Models.GameMaps;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Location;
using GameLibrary.Terrain;
using GameLibrary.Utilities;
using MercuryLibrary.ImageComponents;

namespace GameMaker.Services.Maps;

public class TerrainService(IGameDataService gameDataService, ILocationService locationService) : ITerrainService
{
    #region Constants

    // metres of rock past a painted edge, about a tile
    private const float Spill = 1.0f;

    // levels: a step of 0.2 or more is a wall and stops walking, a lower one is walked up and down. A little under it,
    // because the drawn edges are softened
    private const float LowestWall = 0.18f;

    // written into every picture made here. A picture without it is someone's own art and is never replaced or removed
    private const string Mark = "MercuryGameMaker Terrain";

    #endregion

    #region Fields

    private readonly ConcurrentDictionary<Guid, TerrainDrawing> _drawings = [];

    // maps drawn since the last save
    private readonly ConcurrentDictionary<Guid, GameMap> _unsaved = [];

    // the newest call for each map: an older one still waiting is skipped
    private readonly ConcurrentDictionary<Guid, int> _calls = [];

    private readonly ConcurrentDictionary<string, (DateTime Written, TerrainTexture Texture)> _textures = [];
    private readonly SemaphoreSlim _one = new(1, 1);
    private readonly List<(GameMap Map, string? Cliffs, string? Height)> _claimed = [];

    // every picture a map has had written, so the ones no map uses any more can go
    private readonly ConcurrentDictionary<(string Graphics, int Id), bool> _written = [];
    private int _drawingCount;
    private int _file;
    private bool _swept;

    #endregion

    #region Properties

    private string Graphics => locationService.GraphicsDirectory!;

    private string TextureFolder => Path.Combine(Graphics, "Terrain");

    private static string Cache => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MercuryGameMaker", "cache", "terrain");

    #endregion

    #region Methods

    public string[] RockTextures()
    {
        return Directory.Exists(TextureFolder) ? [.. Directory.GetFiles(TextureFolder, "*.png").Select(x => Path.GetFileNameWithoutExtension(x)).Order()] : [];
    }

    public TerrainDrawing? Drawing(GameMap map) => _drawings.GetValueOrDefault(map.Guid);

    public bool HasOwnArt(GameMap map)
    {
        RememberWritten();
        return IsOwnArt(CliffsPath(map.Id)) || IsOwnArt(HeightPath(map.Id));
    }

    public bool NeedsDrawing(GameMap map)
    {
        return map.Terrain is { IsBlank: false } terrain && Drawing(map) is null && !HasOwnArt(map)
               && (terrain.WrittenId != map.Id || !File.Exists(CliffsPath(map.Id)) || !File.Exists(HeightPath(map.Id)));
    }

    public async Task<bool> Draw(GameMap map)
    {
        if (map.Terrain is not { } terrain) return false;

        var call = _calls.AddOrUpdate(map.Guid, 1, (_, last) => last + 1);
        Interlocked.Increment(ref _drawingCount);
        await _one.WaitAsync();
        try
        {
            if (_calls[map.Guid] != call) return false;

            // copied here, so painting on while it draws doesn't change what it's drawing
            var tile = gameDataService.GridSize;
            var width = map.Width * tile;
            var height = map.Height * tile;
            terrain.Fit(width, height);
            var cells = (ushort[]) terrain.Cells.Clone();
            var rockCells = (byte[]) terrain.RockCells.Clone();
            var columns = terrain.Columns;
            var rocks = Enumerable.Range(0, terrain.MoreRocks.Count + 1).Select(terrain.RockAt).ToArray();
            var look = new TerrainLook { Seed = terrain.Seed, Spill = Spill, RowsPerLevel = (float) gameDataService.GameSettings.RowsPerLevel };
            var ground = new MapLayer(MapLayerType.Ground).ImagePath(Graphics, map.Id);

            _drawings[map.Guid] = terrain.IsBlank
                ? new TerrainDrawing(null, null, null, [])
                : await Task.Run(() => Draw(cells, rockCells, columns, width, height, look, rocks, ground));
            _unsaved[map.Guid] = map;
            return true;
        }
        finally
        {
            _one.Release();
            Interlocked.Decrement(ref _drawingCount);
        }
    }

    public async Task Finish()
    {
        while (Volatile.Read(ref _drawingCount) > 0) await Task.Delay(50);
    }

    public void Claim()
    {
        _claimed.Clear();
        RememberWritten();
        foreach (var map in gameDataService.GameMaps)
        {
            if (map.Terrain is not { } terrain || HasOwnArt(map)) continue;

            if (_unsaved.ContainsKey(map.Guid) && Drawing(map) is { } drawing)
            {
                _claimed.Add((map, drawing.CliffsPath, drawing.HeightPath));
                terrain.WrittenId = drawing.CliffsPath is null ? null : map.Id;
                terrain.Blocked = drawing.Blocked;
                continue;
            }

            // only its id changed: its pictures follow it. Copied out first, two maps can swap ids
            if (terrain.WrittenId is not { } old || old == map.Id || !File.Exists(CliffsPath(old)) || !File.Exists(HeightPath(old))) continue;

            Sweep();
            var name = NextName();
            var cliffs = Path.Combine(Cache, $"{name}_cliffs.png");
            var height = Path.Combine(Cache, $"{name}_height.png");
            File.Copy(CliffsPath(old), cliffs, true);
            File.Copy(HeightPath(old), height, true);
            _claimed.Add((map, cliffs, height));
            terrain.WrittenId = map.Id;
        }
    }

    public void Write()
    {
        foreach (var (map, cliffs, height) in _claimed)
        {
            if (cliffs is not null && height is not null)
            {
                Replace(cliffs, CliffsPath(map.Id));
                Replace(height, HeightPath(map.Id));
            }

            _unsaved.TryRemove(map.Guid, out _);
        }

        _claimed.Clear();

        // painted away, moved to another id, or the map was deleted
        var used = gameDataService.GameMaps.Select(x => x.Terrain?.WrittenId).OfType<int>().ToHashSet();
        foreach (var written in _written.Keys.Where(x => x.Graphics == Graphics && !used.Contains(x.Id)).ToArray())
        {
            foreach (var path in new[] { CliffsPath(written.Id), HeightPath(written.Id) })
            {
                if (File.Exists(path) && !IsOwnArt(path)) File.Delete(path);
            }

            _written.TryRemove(written, out _);
        }

        RememberWritten();
    }

    #endregion

    #region Private Methods

    private string CliffsPath(int id) => new MapLayer(MapLayerType.Cliffs).ImagePath(Graphics, id);

    private string HeightPath(int id) => WaterBuilder.HeightPath(Graphics, id);

    private void RememberWritten()
    {
        foreach (var map in gameDataService.GameMaps)
        {
            if (map.Terrain?.WrittenId is { } id) _written[(Graphics, id)] = true;
        }
    }

    // a picture that's there and wasn't made here
    private static bool IsOwnArt(string path) => File.Exists(path) && File.ReadAllBytes(path).AsSpan().IndexOf(System.Text.Encoding.ASCII.GetBytes(Mark)) < 0;

    private string NextName() => $"{Environment.ProcessId}_{Interlocked.Increment(ref _file)}";

    private async Task<TerrainDrawing> Draw(ushort[] cells, byte[] rockCells, int columns, int width, int height, TerrainLook look, MapRock[] rocks, string groundPath)
    {
        var textures = await Textures(rocks, rockCells);
        var ground = File.Exists(groundPath) ? await ReadPicture(groundPath) : default;

        var painting = new TerrainPainting(width, height);
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var from = (y / MapTerrain.CellSize * columns) + (x / MapTerrain.CellSize);
            var cell = cells[from];
            painting.Rocks[(y * width) + x] = rockCells[from];
            painting.Levels[(y * width) + x] = (float) MapTerrain.LevelOf(cell);
            painting.Cliffs[(y * width) + x] = MapTerrain.IsCliff(cell);
            painting.CliffHeights[(y * width) + x] = (float) MapTerrain.CliffHeight(cell);
        }

        var picture = TerrainPainter.Paint(painting, new TerrainShape(painting, look), look, textures, ground.Pixels, ground.Width, ground.Height);

        Sweep();
        var name = NextName();
        var cliffsPath = Path.Combine(Cache, $"{name}_cliffs.png");
        var heightPath = Path.Combine(Cache, $"{name}_height.png");
        await WritePicture(cliffsPath, picture.Combine(), width, height);
        await WritePicture(heightPath, HeightPixels(picture.Levels), width, height);
        return new TerrainDrawing(cliffsPath, heightPath, new SceneHeights(width, height, picture.Levels),
            picture.Blocked(MapTerrain.CellSize, LowestWall, look.RowsPerLevel));
    }

    // the textures of every rock. One whose picture is gone gets another's, so the map can still be drawn
    private async Task<TerrainRock[]> Textures(MapRock[] rocks, byte[] rockCells)
    {
        var used = rockCells.Distinct().ToHashSet();
        var found = new TerrainRock?[rocks.Length];
        for (var i = 0; i < rocks.Length; i++)
        {
            if (used.Contains((byte) i) && await Texture(rocks[i].Rock) is { } texture) found[i] = new TerrainRock(texture, await Texture(rocks[i].Patches));
        }

        var any = found.FirstOrDefault(x => x is not null)
                  ?? throw new InvalidOperationException($"There's no rock texture to draw with. Put a picture that repeats without seams in {TextureFolder}, then pick it as the Rock.");
        return [.. found.Select(x => x ?? any)];
    }

    private async Task<TerrainTexture?> Texture(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;

        var path = Path.Combine(TextureFolder, name + ".png");
        if (!File.Exists(path)) return null;

        var written = File.GetLastWriteTimeUtc(path);
        if (_textures.TryGetValue(path, out var kept) && kept.Written == written) return kept.Texture;

        var (pixels, width, height) = await ReadPicture(path);
        var texture = new TerrainTexture(pixels!, width, height);
        _textures[path] = (written, texture);
        return texture;
    }

    // the numbers a heights file holds (see SceneHeights): the high byte in red, the low one in green, blue on where there's a height
    private static byte[] HeightPixels(float[] levels)
    {
        var pixels = new byte[levels.Length * 4];
        for (var i = 0; i < levels.Length; i++)
        {
            var value = Math.Clamp((int) MathF.Round(levels[i] * SceneHeights.StepsPerUnit) + SceneHeights.Zero, 0, ushort.MaxValue);
            pixels[i * 4] = (byte) (value >> 8);
            pixels[(i * 4) + 1] = (byte) value;
            pixels[(i * 4) + 2] = 255;
            pixels[(i * 4) + 3] = 255;
        }

        return pixels;
    }

    private static async Task<(byte[]? Pixels, int Width, int Height)> ReadPicture(string path)
    {
        await using var file = File.OpenRead(path);
        var decoder = await BitmapDecoder.CreateAsync(file.AsRandomAccessStream());
        var data = await decoder.GetPixelDataAsync(BitmapPixelFormat.Rgba8, BitmapAlphaMode.Straight, new BitmapTransform(),
            ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
        return (data.DetachPixelData(), (int) decoder.PixelWidth, (int) decoder.PixelHeight);
    }

    private static async Task WritePicture(string path, byte[] pixels, int width, int height)
    {
        using var stream = new InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
        encoder.SetPixelData(BitmapPixelFormat.Rgba8, BitmapAlphaMode.Straight, (uint) width, (uint) height, 96, 96, pixels);
        await encoder.BitmapProperties.SetPropertiesAsync(new BitmapPropertySet { ["/tEXt/{str=Software}"] = new BitmapTypedValue(Mark, Windows.Foundation.PropertyType.String) });
        await encoder.FlushAsync();
        stream.Seek(0);
        await using var file = File.Create(path);
        await stream.AsStreamForRead().CopyToAsync(file);
    }

    // written beside the old picture and swapped in, so it's always either the old one or the new one
    private static void Replace(string from, string to)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
        var temp = to + ".saving";
        File.Copy(from, temp, true);
        File.Move(temp, to, true);
    }

    // drawings left in the cache by earlier visits, cleared once. A recent one can belong to another open editor
    private void Sweep()
    {
        if (_swept) return;

        _swept = true;
        Directory.CreateDirectory(Cache);
        foreach (var file in Directory.GetFiles(Cache, "*.png").Where(x => File.GetLastWriteTimeUtc(x) < DateTime.UtcNow.AddDays(-2)))
        {
            try
            {
                File.Delete(file);
            }
            catch (IOException)
            {
                // in use, it goes another time
            }
        }
    }

    #endregion
}
