using GameLibrary.Models.GameMaps;
using MercuryLibrary.WinUI3Components;

namespace GameLibrary.Models.Animations;

/// <summary>
/// A light the animation gives off, starting on a frame: a fireball lighting the ground it flies over, a heal's glow, the
/// flash of a lightning strike. It lights the dark like a placed light (on a map with heights it stops at walls), fading
/// in and out over its fade frames. X/Y is its spot from the middle of the target in unscaled pixels, like the cells, and
/// it moves and turns with the animation. The light's own X/Y aren't used.
/// </summary>
public class AnimationLight : PropertyChangedUpdater
{
    #region Properties

    public int Frame
    {
        get;
        set => SetField(ref field, value);
    } = 1;

    // how many frames it lasts (60 is a second)
    public int Frames
    {
        get;
        set => SetField(ref field, value);
    } = 30;

    // frames it takes to fade in at its start and out at its end
    public int FadeFrames
    {
        get;
        set => SetField(ref field, value);
    } = 6;

    public double X
    {
        get;
        set => SetField(ref field, value);
    }

    public double Y
    {
        get;
        set => SetField(ref field, value);
    }

    // the light's colour, reach, brightness, softness, flicker and cone (Shows and Elevation aren't used: it always shows,
    // at the height of its spot on the target)
    public MapLight Light
    {
        get;
        set => SetField(ref field, value);
    } = new() { Kind = Enumerations.LightKind.Magic, Color = "#C090FF", Radius = 200, Flicker = 0.25, FlickerSpeed = 2.0, Softness = 0.9 };

    #endregion

    #region Methods

    // the last frame it shows on
    public int LastFrame => Frame + Math.Max(Frames, 1) - 1;

    // how far it's faded in on a frame of the animation, 0 to 1
    public float FadeAt(int frame)
    {
        var age = frame - Frame;
        var left = LastFrame - frame;
        if (age < 0 || left < 0) return 0;

        var fade = Math.Max(FadeFrames, 0);
        if (fade == 0) return 1;

        return (float) Math.Clamp(Math.Min((age + 1.0) / fade, (left + 1.0) / fade), 0.0, 1.0);
    }

    #endregion
}
