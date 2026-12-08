using GameLibrary.Utilities;
using MercuryLibrary.ImageComponents;
using MercuryLibrary.WinUI3Components;
using Microsoft.UI;

namespace GameLibrary.Models.Animations;

/// <summary>
/// A cloud of smoke drawn from code, starting on a frame (user, 2026-12-07): a smoke bomb, a puff of dust, the smoke
/// of a blast. Its puffs pop out of its spot, roll outward and slow, hang thick for a while, then thin and drift apart.
/// It can be the whole animation, or sit on top of cells and Effekseer effects. Every play is a slightly different
/// cloud. Sizes are unscaled map pixels, like the cells.
/// </summary>
public class AnimationSmoke : PropertyChangedUpdater
{
    #region Properties

    public int Frame
    {
        get;
        set => SetField(ref field, value);
    } = 1;

    // where it comes out, from the middle of the target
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

    // the colour of the smoke, as #RRGGBB (it's shaded lighter on top)
    public string Color
    {
        get;
        set => SetField(ref field, value);
    } = "#C8C8CD";

    // how many puffs make it up
    public int Puffs
    {
        get;
        set => SetField(ref field, value);
    } = 24;

    // how wide one puff is when it's grown, in pixels
    public double PuffSize
    {
        get;
        set => SetField(ref field, value);
    } = 48;

    // how far the puffs roll out from its spot, in pixels
    public double Radius
    {
        get;
        set => SetField(ref field, value);
    } = 60;

    // how far the puffs rise over its frames, in pixels
    public double Rise
    {
        get;
        set => SetField(ref field, value);
    } = 30;

    // how far it drifts sideways over its frames, in pixels (wind; negative is left)
    public double Drift
    {
        get;
        set => SetField(ref field, value);
    }

    // how thick it is, as a percent: 100 hides what's behind it
    public double Density
    {
        get;
        set => SetField(ref field, value);
    } = 85;

    // how much of its frames it stays thick before it thins away, as a percent
    public double Hold
    {
        get;
        set => SetField(ref field, value);
    } = 45;

    // how much the puffs turn and churn, as a percent: 0 is still
    public double Churn
    {
        get;
        set => SetField(ref field, value);
    } = 50;

    // how round it spreads, as a percent: 100 is a ball, lower sits it flat on the ground
    public double Roundness
    {
        get;
        set => SetField(ref field, value);
    } = 60;

    // how many frames it lasts (60 is a second)
    public int Frames
    {
        get;
        set => SetField(ref field, value);
    } = 90;

    #endregion

    #region Methods

    // the last frame it shows on
    public int LastFrame => Frame + Math.Max(Frames, 1) - 1;

    // the cloud this many frames after it started (0 is its first frame), sized for the scale the map is drawn at.
    // Seed makes every play a different cloud. Its spot is left to the caller
    public void ApplyTo(Smoke smoke, int age, double scale, int seed)
    {
        smoke.Color = Color.ToColorOr(Colors.LightGray);
        smoke.Puffs = Math.Max(Puffs, 1);
        smoke.PuffSize = (float) (PuffSize * scale);
        smoke.Radius = (float) (Radius * scale);
        smoke.Rise = (float) (Rise * scale);
        smoke.Drift = (float) (Drift * scale);
        smoke.Density = (float) (Density / 100.0);
        smoke.Hold = (float) (Hold / 100.0);
        smoke.Churn = (float) (Churn / 100.0);
        smoke.Squash = (float) Math.Clamp(Roundness / 100.0, 0.1, 1.0);
        smoke.Looping = false;
        smoke.Duration = Math.Max(Frames, 1) / 60f;
        smoke.Age = age / 60f;
        smoke.Seed = seed;
    }

    #endregion
}
