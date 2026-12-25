namespace GameLibrary.Terrain;

/// <summary>
/// The finished pictures of a map's terrain, all the size of the map: the rock (cliffs and walls), the shade at its foot,
/// the dark line along drops that face away, and the height of the surface shown at every pixel. Colours are four bytes a
/// pixel (red, green, blue, alpha, not multiplied by the alpha).
/// </summary>
public sealed class TerrainPicture(int width, int height)
{
    public int Width { get; } = width;

    public int Height { get; } = height;

    public byte[] Rock { get; } = new byte[width * height * 4];

    public byte[] Shade { get; } = new byte[width * height * 4];

    // levels, as the game reads them
    public float[] Levels { get; } = new float[width * height];

    // the shade with the rock over it, as one picture
    public byte[] Combine()
    {
        var result = new byte[Rock.Length];
        for (var i = 0; i < result.Length; i += 4)
        {
            var rock = Rock[i + 3] / 255.0f;
            var shade = Shade[i + 3] / 255.0f * (1 - rock);
            var alpha = rock + shade;
            if (alpha <= 0) continue;

            for (var k = 0; k < 3; k++) result[i + k] = (byte) Math.Clamp(((Rock[i + k] * rock) + (Shade[i + k] * shade)) / alpha, 0, 255);
            result[i + 3] = (byte) MathF.Round(alpha * 255);
        }

        return result;
    }

    // where nobody can walk, in cells of this many pixels: on the rock, and over an edge with a drop. A step lower than
    // the lowest wall is walked up and down, whatever rock shows on it
    public bool[] Blocked(int cell, float lowestWall, float rowsPerLevel)
    {
        var columns = (Width + cell - 1) / cell;
        var rows = (Height + cell - 1) / cell;
        var rock = new bool[columns * rows];
        var low = new float[columns * rows];
        var high = new float[columns * rows];
        Parallel.For(0, rows, row =>
        {
            for (var column = 0; column < columns; column++)
            {
                var i = (row * columns) + column;
                var (count, covered) = (0, 0);
                low[i] = float.MaxValue;
                high[i] = float.MinValue;
                for (var y = row * cell; y < Math.Min(Height, (row + 1) * cell); y++)
                for (var x = column * cell; x < Math.Min(Width, (column + 1) * cell); x++)
                {
                    var pixel = (y * Width) + x;
                    count++;
                    if (Rock[(pixel * 4) + 3] > 127) covered++;
                    low[i] = MathF.Min(low[i], Levels[pixel]);
                    high[i] = MathF.Max(high[i], Levels[pixel]);
                }

                rock[i] = covered * 2 >= count;
            }
        });

        // a wall's face climbs a level in RowsPerLevel rows, so it takes this many to tell its height from its foot
        var tall = (int) MathF.Ceiling(lowestWall * rowsPerLevel / cell) + 1;
        const int wide = 4;
        var blocked = new bool[columns * rows];
        Parallel.For(0, rows, row =>
        {
            for (var column = 0; column < columns; column++)
            {
                var i = (row * columns) + column;
                blocked[i] = Rise(column, row, 1, 1) >= lowestWall || (rock[i] && Rise(column, row, wide, tall) >= lowestWall);
            }
        });
        return blocked;

        float Rise(int column, int row, int across, int down)
        {
            var lowest = float.MaxValue;
            var highest = float.MinValue;
            for (var r = Math.Max(0, row - down); r <= Math.Min(rows - 1, row + down); r++)
            for (var c = Math.Max(0, column - across); c <= Math.Min(columns - 1, column + across); c++)
            {
                lowest = MathF.Min(lowest, low[(r * columns) + c]);
                highest = MathF.Max(highest, high[(r * columns) + c]);
            }

            return highest - lowest;
        }
    }
}
