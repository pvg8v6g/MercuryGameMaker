using MercuryLibrary.ImageComponents;

namespace GameLibrary.Utilities;

/// <summary>
/// Who is in front on a map with heights (Graphics\Maps\Height\map{id}.png), the same way in the game and in the editor.
/// Every pixel of the map art stands on the ground at its row plus its height times the game's Rows Per Level; a
/// character or prop stands at its feet's row plus the height of the surface under it. The art hides them wherever it
/// stands nearer the camera. A map without heights sorts by feet as before.
/// </summary>
public static class MapDepth
{
    #region Constants

    // drawn just after the ground (-100), so the ground art decides who is in front of what comes after it: the
    // characters, the props and the wading cut (-91). The water (-90) is never hidden
    public const int Z = -95;

    // how far apart (screen rows) two samples are when telling walkable ground from a wall
    private const float Probe = 4.0f;

    // walkable ground moves back along the ground as you go up the picture (a whole row a row when flat, about a third on
    // the slope at a rock's foot); a wall's pixels all stand on the same ground row (none, or less under an overhang).
    // Anything moving back less than this a row is a wall
    private const float WalkableSlope = 0.1f;

    // going from one pixel of ground to the next, walkable ground moves back at least this much of a row for each row
    // moved up the picture (a whole row when flat); a rock face hardly moves back at all, so the way onto it isn't ground
    private const float StepSlope = 0.4f;

    // sideways, walkable ground changes its row by at most this much for each pixel moved
    private const float SideSlope = 0.5f;

    // rows of give for rounding in the heights
    private const float Give = 0.5f;

    // ground within this much of someone's Level is the surface they're on, so they always take it: it stands where they
    // stand, so it can never be in front of them. Ground that isn't on their Level never takes them while they're behind
    // something (a Level 1 plateau top doesn't lift someone on Level 0 walking along behind it)
    private const float OnLevel = 0.25f;

    // a small step up or down onto flat open ground (out of a stream over a steep bank, onto a kerb) counts as walking.
    // About 60 cm: anything taller in front of them hides them
    private const float SmallStep = 0.12f;

    // how far apart (rows) the samples are that tell flat open ground, and how much it must move back a row
    private const float FlatProbe = 8.0f;
    private const float FlatSlope = 0.6f;

    // at a spawn or a level change, the ground under the feet counts as theirs within this much of their level
    private const float StartReach = 1.0f;

    // moving further than this (map pixels) in one update is a jump, not a step: walking and running move a few pixels
    private const float JumpDistance = 32.0f;

    #endregion

    #region Methods

    // the sprite that says who is in front, for the map's heights drawn at the game's scale. None without heights
    public static SceneDepth? Create(SceneHeights? heights, double rowsPerLevel, double scale)
    {
        if (heights is null) return null;
        return new SceneDepth { Heights = heights, RowsPerUnit = (float) rowsPerLevel, ScaleX = (float) scale, ScaleY = (float) scale, Z = Z };
    }

    // where someone or something stands on the ground: their feet's row plus the height they stand at lifted like the art
    public static float GroundRow(float feetY, float height, double rowsPerLevel) => feetY + (height * (float) rowsPerLevel);

    // the height someone stands at when they arrive (a spawn, a transfer, a level change): the ground under their feet if
    // it's walkable and near their level, otherwise their level itself. Map pixels
    public static float Start(SceneHeights heights, float x, float feetY, int level, double rowsPerLevel)
    {
        var under = heights.At(x, feetY);
        return !float.IsNaN(under) && Math.Abs(under - level) <= StartReach && Walkable(heights, x, feetY, rowsPerLevel) ? under : level;
    }

    // where someone stands after a step. They take the ground under their feet when the way from the pixel they last stood
    // on to this one is walkable ground (flat, up a slope, over a bump), or when it isn't in front of them (coming out from
    // behind a rock), or when it's the surface of their Level. Otherwise their feet are behind a wall or a ledge: they keep
    // their height and the art hides them
    public static Footing Follow(SceneHeights heights, float x, float feetY, int level, Footing previous, double rowsPerLevel)
    {
        var under = heights.At(x, feetY);
        if (float.IsNaN(under)) return previous;

        var mine = GroundRow(feetY, previous.Height, rowsPerLevel);
        var walked = Joined(heights, previous.X, previous.Y, x, feetY, rowsPerLevel);
        var outFromBehind = GroundRow(feetY, under, rowsPerLevel) <= mine + Give;
        var smallStep = Math.Abs(under - previous.Height) <= SmallStep && Flat(heights, x, feetY, rowsPerLevel);
        var onLevel = Math.Abs(under - level) <= OnLevel;
        if (walked || outFromBehind || smallStep || onLevel) return new Footing(under, x, feetY, x, feetY);

        // still behind something
        return previous with { LastX = x, LastY = feetY };
    }

    // whether someone moved further than a step since the last update (a Set Position, a jump in a cutscene): their height
    // is worked out afresh, as on arriving
    public static bool Jumped(Footing previous, float x, float feetY) => Math.Abs(x - previous.LastX) + Math.Abs(feetY - previous.LastY) > JumpDistance;

    // a prop is on the level of the highest surface its base point is on (a crate on a raised platform), the ground otherwise.
    // The base point is the bottom of the picture, the pixel above it is the one standing on the map
    public static int SurfaceLevel(IEnumerable<GameLibrary.Models.Areas.MapArea> areas, double x, double y)
    {
        return areas.Where(area => area.IsSurface && area.Contains(x, y - 1)).Select(area => area.Level).DefaultIfEmpty(0).Max();
    }

    #endregion

    #region Private Methods

    // the height someone stands at and the map pixel (their feet) it was taken from, and where their feet were last update
    public readonly record struct Footing(float Height, float X, float Y, float LastX, float LastY)
    {
        public Footing(float height, float x, float y) : this(height, x, y, x, y)
        {
        }
    }

    // whether the way from one map pixel to another is walkable ground: flat, up or down a slope, over a bump. Going up the
    // picture walkable ground moves back; a rock face hardly does
    private static bool Joined(SceneHeights heights, float fromX, float fromY, float x, float y, double rowsPerLevel)
    {
        var from = heights.At(fromX, fromY);
        var to = heights.At(x, y);
        if (float.IsNaN(from) || float.IsNaN(to)) return false;

        var change = GroundRow(y, to, rowsPerLevel) - GroundRow(fromY, from, rowsPerLevel);
        var up = y - fromY;
        return Math.Abs(change - up) <= ((1.0f - StepSlope) * Math.Abs(up)) + (SideSlope * Math.Abs(x - fromX)) + Give;
    }

    // flat open ground: it moves back nearly a whole row a row
    private static bool Flat(SceneHeights heights, float x, float y, double rowsPerLevel)
    {
        var here = heights.At(x, y);
        var above = heights.At(x, y - FlatProbe);
        if (float.IsNaN(here) || float.IsNaN(above)) return false;

        return GroundRow(y, here, rowsPerLevel) - GroundRow(y - FlatProbe, above, rowsPerLevel) >= FlatSlope * FlatProbe;
    }

    private static bool Walkable(SceneHeights heights, float x, float y, double rowsPerLevel)
    {
        var here = heights.At(x, y);
        var above = heights.At(x, y - Probe);
        if (float.IsNaN(here) || float.IsNaN(above)) return true;

        var back = GroundRow(y, here, rowsPerLevel) - GroundRow(y - Probe, above, rowsPerLevel);
        return back >= WalkableSlope * Probe;
    }

    #endregion
}
