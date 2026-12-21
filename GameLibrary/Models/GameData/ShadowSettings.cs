using MercuryLibrary.WinUI3Components;

namespace GameLibrary.Models.GameData;

/// <summary>
/// Character shadows (System page): a soft shadow under everyone's feet, a shadow from the sun by day and the moon by
/// night that turns and stretches with the clock, and shadows thrown away from torches and lamps. Drawn from each
/// character's own picture, so nothing has to be painted. A page whose character shouldn't have one (a ghost, a wisp)
/// turns it off in its Light settings.
/// </summary>
public class ShadowSettings : PropertyChangedUpdater
{
    #region Properties

    public bool Enabled
    {
        get;
        set => SetField(ref field, value);
    } = true;

    // how dark the soft shadow right under the feet is, 0 to 1
    public double Contact
    {
        get;
        set => SetField(ref field, Math.Clamp(value, 0, 1));
    } = 0.35;

    // a shadow from the sun and the moon on outdoor maps (never indoors or on a map with Darkness)
    public bool Sun
    {
        get;
        set => SetField(ref field, value);
    } = true;

    // how dark the sun's shadow is at midday, 0 to 1
    public double SunStrength
    {
        get;
        set => SetField(ref field, Math.Clamp(value, 0, 1));
    } = 0.3;

    // a shadow from the moon at night too, off by default: next to a torch's shadow two shadows read as too much
    public bool Moon
    {
        get;
        set => SetField(ref field, value);
    }

    // how dark the moon's shadow is, 0 to 1 (the night's tint darkens it further)
    public double MoonStrength
    {
        get;
        set => SetField(ref field, Math.Clamp(value, 0, 1));
    } = 0.35;

    // the hour the sun stands at when day and night is off (15 is mid-afternoon)
    public double SunHour
    {
        get;
        set => SetField(ref field, Math.Clamp(value, 0, 24));
    } = 15;

    // shadows thrown away from the lights drawn from code (torches, lamps, campfires, the leader's lantern)
    public bool Lights
    {
        get;
        set => SetField(ref field, value);
    } = true;

    // how dark a light's shadow is right next to a bright light, 0 to 1
    public double LightStrength
    {
        get;
        set => SetField(ref field, Math.Clamp(value, 0, 1));
    } = 0.5;

    // how many lights each character takes shadows from at once, the brightest first
    public int MostLights
    {
        get;
        set => SetField(ref field, Math.Clamp(value, 0, 8));
    } = 2;

    // on outdoor maps with heights, cliffs, walls, buildings and rocks throw their own shadows from the sun, turning with
    // the clock (in place of a painted Shadow layer)
    public bool Terrain
    {
        get;
        set => SetField(ref field, value);
    } = true;

    // how dark the land's own sun shadows are, 0 to 1
    public double TerrainStrength
    {
        get;
        set => SetField(ref field, Math.Clamp(value, 0, 1));
    } = 0.35;

    // how blurred the shadows are, in screen pixels (0 is sharp)
    public double Softness
    {
        get;
        set => SetField(ref field, Math.Clamp(value, 0, 20));
    } = 1.5;

    // the colour of a full shadow
    public string Color
    {
        get;
        set => SetField(ref field, value);
    } = "#080A14";

    #endregion
}
