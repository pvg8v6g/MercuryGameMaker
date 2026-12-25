namespace GameLibrary.Terrain;

/// <summary>
/// How a map's cliffs and walls look. Lengths are in metres (one Level is <see cref="LevelHeight"/> metres), so the look
/// is the same whatever size it's drawn at. The defaults are the look approved for Cordova.
/// </summary>
public sealed record TerrainLook
{
    // map pixels to a metre, and how many map rows a metre of height lifts a surface up the picture (185 rows a level)
    public const float PixelsPerMetre = 48.3193f;

    public const float LevelHeight = 5.0f;

    public float RowsPerLevel { get; init; } = 185.0f;

    // a different number gives different rocks from the same painting
    public int Seed { get; init; } = 1;

    // how far a painted edge wanders, so it never looks drawn
    public float Wander { get; init; } = 0.3f;

    // cliffs: how far apart the peaks are, how high they stand and how much that varies, how round their tips are
    public float PeakSpacing { get; init; } = 2.8f;

    public float PeakHeight { get; init; } = 12.0f;

    public float PeakLow { get; init; } = 0.35f;

    public float PeakHigh { get; init; } = 1.15f;

    public float PeakRound { get; init; } = 0.3f;

    public float PeakPower { get; init; } = 1.5f;

    // walls: the rock lumps along every drop at least this high (metres), and how close together they are
    public float SmallestWall { get; init; } = 1.5f;

    public float WallLumpSpacing { get; init; } = 0.7f;

    // a passage between two walls keeps its floor clear: rock reaches only this far out from them
    public float PassageWidth { get; init; } = 3.4f;

    public float PassageRock { get; init; } = 0.6f;

    // how far rock may stand out past the edges as they're painted, 0 for as far as it likes. Painted by hand it has to stay
    // close, or it covers ground the brush never touched
    public float Spill { get; init; }

    // how many metres one repeat of the rock texture covers, and how much of the rock shows the second texture
    public float TextureSize { get; init; } = 3.0f;

    public float PatchSize { get; init; } = 1.8f;

    public float PatchAmount { get; init; } = 0.13f;
}
