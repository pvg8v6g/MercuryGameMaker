using System.ComponentModel.DataAnnotations;

namespace GameLibrary.Enumerations;

/// <summary>
/// How a map's water looks, one of the water styles the game draws: the sea, a clear river, a dark cave pool, a murky
/// swamp or the cold grey of a dam.
/// </summary>
public enum WaterStylePreset
{
    Sea,

    [Display(Name = "Clear River")]
    ClearRiver,

    [Display(Name = "Cave Pool")]
    CavePool,
    Swamp,
    Dam
}
