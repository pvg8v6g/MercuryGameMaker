using GameLibrary.Enumerations;
using GameLibrary.Models.GameMaps;

namespace GameLibrary.Utilities;

/// <summary>
/// What each kind of light starts as. Picking a kind in the editor applies its preset; everything stays editable.
/// </summary>
public static class LightPresets
{
    #region Types

    public sealed record Preset(string Color, double Radius, double Elevation, double Intensity, double Softness, double Flicker, double FlickerSpeed);

    #endregion

    #region Methods

    public static Preset? For(LightKind kind) => kind switch
    {
        LightKind.Torch => new Preset("#FFB060", 260, 0.3, 1.0, 0.8, 0.5, 1.0),
        LightKind.Candle => new Preset("#FFC880", 110, 0.15, 0.8, 0.9, 0.35, 1.3),
        LightKind.Lamp => new Preset("#FFD8A0", 220, 0.35, 1.0, 0.85, 0.08, 0.6),
        LightKind.Campfire => new Preset("#FF8C3C", 320, 0.1, 1.1, 0.8, 0.9, 1.4),
        LightKind.Brazier => new Preset("#FF9A48", 300, 0.2, 1.1, 0.8, 0.7, 1.2),
        LightKind.Moonlight => new Preset("#9CB8FF", 420, 1.5, 0.6, 1.0, 0.0, 1.0),
        LightKind.Magic => new Preset("#C090FF", 200, 0.25, 1.0, 0.9, 0.25, 2.0),
        LightKind.Crystal => new Preset("#6EC8FF", 240, 0.15, 0.9, 1.0, 0.0, 1.0),
        LightKind.LitWindow => new Preset("#FFC870", 140, 0.25, 0.9, 0.7, 0.05, 0.5),
        _ => null
    };

    // sets the light to its kind's preset (Custom changes nothing)
    public static void Apply(MapLight light, LightKind kind)
    {
        light.Kind = kind;
        if (For(kind) is not { } preset) return;

        light.Color = preset.Color;
        light.Radius = preset.Radius;
        light.Elevation = preset.Elevation;
        light.Intensity = preset.Intensity;
        light.Softness = preset.Softness;
        light.Flicker = preset.Flicker;
        light.FlickerSpeed = preset.FlickerSpeed;
    }

    #endregion
}
