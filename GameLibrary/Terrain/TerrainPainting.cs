namespace GameLibrary.Terrain;

/// <summary>
/// What's painted on a map: the level of the ground at every map pixel, and where the cliffs are (rock nobody walks on).
/// Off the edge of the painting the edge carries on.
/// </summary>
public sealed class TerrainPainting(int width, int height)
{
    public int Width { get; } = width;

    public int Height { get; } = height;

    // where its top left sits in the world, in map pixels, so maps next to each other get rock that carries on across
    public int OriginX { get; init; }

    public int OriginY { get; init; }

    public float[] Levels { get; } = new float[width * height];

    public bool[] Cliffs { get; } = new bool[width * height];

    // how tall the cliffs are in levels, 0 for the look's own height
    public float[] CliffHeights { get; } = new float[width * height];

    // which of the rocks it's drawn with a cliff or wall has where it stands
    public byte[] Rocks { get; } = new byte[width * height];

    public int Index(int x, int y) => (Math.Clamp(y, 0, Height - 1) * Width) + Math.Clamp(x, 0, Width - 1);
}
