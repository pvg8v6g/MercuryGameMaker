using System.ComponentModel.DataAnnotations;

namespace GameLibrary.Enumerations;

/// <summary>
/// The kind of a light placed on a map. Each kind is a preset (its colour, reach, height and flicker, see
/// LightPresets): picking one sets those, and they can be changed afterwards. Custom sets nothing.
/// </summary>
public enum LightKind
{
    Torch,
    Candle,
    Lamp,
    Campfire,
    Brazier,
    Moonlight,
    Magic,
    Crystal,
    [Display(Name = "Lit Window")]
    LitWindow,
    Custom
}
