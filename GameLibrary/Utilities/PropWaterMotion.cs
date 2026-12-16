using System.Numerics;

namespace GameLibrary.Utilities;

/// <summary>
/// Where the water meets a prop standing or floating in it, and how a floating one moves, shared by the game and the
/// editor's preview so they look the same. Depth is in levels (the water's units), pictures in their own pixels.
/// </summary>
public static class PropWaterMotion
{
    #region Constants

    // the water rises this many of the picture's pixels up a prop for each level it's deep, the same as a wading character
    public const float PixelsPerDepth = 40;

    // a floating prop bobs this many pixels up and down, once every BobSeconds
    public const float BobPixels = 0.8f;
    public const double BobSeconds = 2.6;

    // and sways with the current at most this many pixels each way (in a fast river), once every SwaySeconds
    public const float MostSway = 5;
    public const double SwaySeconds = 7;

    // a current this fast (map pixels a second) gives the most sway
    public const float FullSwayFlow = 80;

    #endregion

    #region Methods

    // the row of the picture (down from its top) where the water's surface meets the prop, none when the water doesn't
    // reach it. A floating prop sinks only to its draft once the water is deep enough to carry it
    public static float? Waterline(float pictureHeight, float depth, bool floats, float draft)
    {
        if (depth <= 0) return null;

        var sunk = depth * PixelsPerDepth;
        if (floats) sunk = Math.Min(sunk, Math.Max(0, draft));
        return Math.Max(0, pictureHeight - 1 - sunk);
    }

    // a floating prop is carried once the water is deeper than its draft
    public static bool IsAfloat(float depth, float draft) => depth * PixelsPerDepth > Math.Max(1, draft);

    // how far a floating prop is from where it was placed (map pixels) at this time: a slow bob, and a sway along the
    // current that grows with its speed. Phase keeps copies from moving together
    public static Vector2 FloatOffset(double seconds, Vector2 flow, double phase)
    {
        var bob = (float) Math.Sin(((seconds / BobSeconds) + phase) * Math.PI * 2) * BobPixels;
        var speed = flow.Length();
        var sway = Vector2.Zero;
        if (speed > 0.01f)
        {
            var reach = MostSway * Math.Min(1.0f, speed / FullSwayFlow);
            sway = flow / speed * reach * (float) Math.Sin(((seconds / SwaySeconds) + (phase * 1.7)) * Math.PI * 2);
        }

        return new Vector2(sway.X, sway.Y + bob);
    }

    // how wide the prop is where the water meets it, for the curve of the cut: most of the picture's width
    public static float CutWidth(float pictureWidth) => Math.Max(4, pictureWidth * 0.7f);

    #endregion
}
