using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text.Json.Serialization;

namespace GameLibrary.Models.GameMaps;

/// <summary>
/// What's painted on a map with the Terrain tool: the level of the ground and where the cliffs are, in cells of
/// <see cref="CellSize"/> map pixels. The map's cliff and height pictures are drawn from it and can always be drawn again.
/// </summary>
public class MapTerrain
{
    #region Constants

    public const int CellSize = 4;

    // a cell holds hundredths of a level counted from this
    public const ushort Ground = 10000;

    public const int StepsPerLevel = 100;

    // from here up it's a cliff, and holds how tall in hundredths of a level
    private const ushort Cliffs = 20000;

    // in front of a painting saved in hundredths, one without it was saved in quarters of a level
    private const string Hundredths = "2:";

    public const int HighestLevel = 8;

    // map pixels round a stroke that get its rock too: a wall stands a little past the edge that was painted
    private const int RockReach = 72;

    #endregion

    #region Properties

    // a different number gives different rocks from the same painting
    public int Seed { get; set; }

    // the map's first rock (see MapRock), number 0 in RockCells
    public string Rock { get; set; } = string.Empty;

    public string Patches { get; set; } = string.Empty;

    // every other rock painted on it, from number 1 up. They stay once used: undo can bring one back
    public List<MapRock> MoreRocks { get; set; } = [];

    // which rock each cell has as it's saved, packed like the painting. Empty when it's the first one everywhere
    public string RockPainting
    {
        get => Array.TrueForAll(RockCells, x => x == 0) ? string.Empty : Pack<byte>(RockCells);
        set => RockCells = string.IsNullOrEmpty(value) ? [] : Unpacked(value);
    }

    // the map id its pictures were last saved under, null when it has none
    public int? WrittenId { get; set; }

    public int Columns { get; set; }

    public int Rows { get; set; }

    // the cells as they're saved: packed small, then written as text
    public string Painting
    {
        get => Hundredths + Pack<ushort>(Cells);
        set => Cells = Unpack(value);
    }

    // whether its cliffs and walls stop walking. Off, only Collision areas do
    public bool StopsWalking { get; set; } = true;

    // where nobody can walk as it's saved, packed like the painting
    public string Blocks
    {
        get => Blocked.Length == 0 ? string.Empty : Pack<bool>(Blocked);
        set => Blocked = string.IsNullOrEmpty(value) ? [] : MemoryMarshal.Cast<byte, bool>(Unpacked(value)).ToArray();
    }

    // the cells nobody can walk on, where they show on the map (not where they were painted). Worked out when its
    // pictures are drawn, and goes with them. Empty when there are none
    [JsonIgnore]
    public bool[] Blocked { get; set; } = [];

    // a row at a time from the top left
    [JsonIgnore]
    public ushort[] Cells { get; set; } = [];

    // the number of the rock each cell has, for any cliff or wall that stands on it
    [JsonIgnore]
    public byte[] RockCells { get; set; } = [];

    // nothing painted, flat ground everywhere
    [JsonIgnore]
    public bool IsBlank => Array.TrueForAll(Cells, x => x == Ground);

    #endregion

    #region Methods

    public static bool IsCliff(ushort cell) => cell >= Cliffs;

    // how tall a cliff is in levels, 0 when it was painted without a height
    public static double CliffHeight(ushort cell) => cell is >= Cliffs and < ushort.MaxValue ? (cell - Cliffs) / (double) StepsPerLevel : 0;

    public static ushort CliffFor(double levels) => (ushort) (Cliffs + (int) Math.Round(Math.Clamp(levels, 0.1, HighestLevel) * StepsPerLevel));

    // whole levels, or parts of one; a cliff counts as Level 0
    public static double LevelOf(ushort cell) => IsCliff(cell) ? 0 : (cell - Ground) / (double) StepsPerLevel;

    public static ushort CellFor(double level) => (ushort) (Ground + (int) Math.Round(Math.Clamp(level, -HighestLevel, HighestLevel) * StepsPerLevel));

    // makes it fit a map of this many pixels, keeping what's painted at the top left. Anything new is flat ground
    public void Fit(int width, int height)
    {
        var columns = Math.Max(1, (width + CellSize - 1) / CellSize);
        var rows = Math.Max(1, (height + CellSize - 1) / CellSize);
        if (columns == Columns && rows == Rows && Cells.Length == columns * rows && RockCells.Length == columns * rows) return;

        Cells = Fit(Cells, columns, rows, Ground);
        RockCells = Fit(RockCells, columns, rows, (byte) 0);
        Columns = columns;
        Rows = rows;
    }

    // the number of a rock on this map, a new one when it isn't there yet
    public byte RockFor(string rock, string patches)
    {
        if (rock == Rock && patches == Patches) return 0;

        var wanted = new MapRock(rock, patches);
        var index = MoreRocks.IndexOf(wanted);
        if (index >= 0) return (byte) (index + 1);
        if (MoreRocks.Count >= byte.MaxValue) return 0;

        MoreRocks.Add(wanted);
        return (byte) MoreRocks.Count;
    }

    public MapRock RockAt(int number) => number > 0 && number <= MoreRocks.Count ? MoreRocks[number - 1] : new MapRock(Rock, Patches);

    // ground that goes evenly from one level to another between two points (map pixels), this wide. Whatever was painted
    // there makes way for it. Its walls get the rock with this number
    public void Slope(double fromX, double fromY, double fromLevel, double toX, double toY, double toLevel, double width, byte rock)
    {
        var dx = toX - fromX;
        var dy = toY - fromY;
        var length = Math.Sqrt((dx * dx) + (dy * dy));
        if (length < CellSize) return;

        (dx, dy) = (dx / length, dy / length);
        for (var row = 0; row < Rows; row++)
        for (var column = 0; column < Columns; column++)
        {
            var x = ((column + 0.5) * CellSize) - fromX;
            var y = ((row + 0.5) * CellSize) - fromY;
            var along = (x * dx) + (y * dy);
            var aside = Math.Abs((x * dy) - (y * dx)) - (width / 2);
            if (along < -RockReach || along > length + RockReach || aside > RockReach) continue;

            RockCells[(row * Columns) + column] = rock;
            if (along < 0 || along > length || aside > 0) continue;

            Cells[(row * Columns) + column] = CellFor(fromLevel + ((toLevel - fromLevel) * along / length));
        }
    }

    // a round dab of the brush: the ground in it, and the rock on it and just past it, where its walls stand. Null leaves
    // either as it is
    public void Dab(double centerX, double centerY, double radius, ushort? ground, byte? rock)
    {
        var reach = ground is null ? radius : radius + RockReach;
        for (var y = Math.Max(0, (int) ((centerY - reach) / CellSize)); y <= Math.Min(Rows - 1, (int) ((centerY + reach) / CellSize)); y++)
        for (var x = Math.Max(0, (int) ((centerX - reach) / CellSize)); x <= Math.Min(Columns - 1, (int) ((centerX + reach) / CellSize)); x++)
        {
            var dx = ((x + 0.5) * CellSize) - centerX;
            var dy = ((y + 0.5) * CellSize) - centerY;
            var away = (dx * dx) + (dy * dy);
            if (rock is { } number && away <= reach * reach) RockCells[(y * Columns) + x] = number;
            if (ground is { } cell && away <= radius * radius) Cells[(y * Columns) + x] = cell;
        }
    }

    #endregion

    #region Private Methods

    private T[] Fit<T>(T[] cells, int columns, int rows, T empty)
    {
        var fitted = new T[columns * rows];
        Array.Fill(fitted, empty);
        if (cells.Length != Columns * Rows) return fitted;

        for (var y = 0; y < Math.Min(rows, Rows); y++) Array.Copy(cells, y * Columns, fitted, y * columns, Math.Min(columns, Columns));
        return fitted;
    }

    private static string Pack<T>(T[] cells) where T : struct
    {
        using var output = new MemoryStream();
        using (var packed = new DeflateStream(output, CompressionLevel.Optimal)) packed.Write(MemoryMarshal.AsBytes(cells.AsSpan()));
        return Convert.ToBase64String(output.ToArray());
    }

    private static ushort[] Unpack(string? text)
    {
        if (string.IsNullOrEmpty(text)) return [];

        var fine = text.StartsWith(Hundredths, StringComparison.Ordinal);
        var bytes = Unpacked(fine ? text[Hundredths.Length..] : text);
        return fine ? MemoryMarshal.Cast<byte, ushort>(bytes).ToArray() : Array.ConvertAll(bytes, FromQuarters);
    }

    private static byte[] Unpacked(string text)
    {
        using var input = new DeflateStream(new MemoryStream(Convert.FromBase64String(text)), CompressionMode.Decompress);
        using var output = new MemoryStream();
        input.CopyTo(output);
        return output.ToArray();
    }

    // ground was counted from 128 and cliffs from 200, 255 being a cliff without a height
    private static ushort FromQuarters(byte cell) => cell switch
    {
        byte.MaxValue => ushort.MaxValue,
        >= 200 => CliffFor((cell - 200) / 4.0),
        _ => CellFor((cell - 128) / 4.0)
    };

    #endregion
}
