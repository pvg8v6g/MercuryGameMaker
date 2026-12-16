using System.ComponentModel.DataAnnotations;

namespace GameLibrary.Enumerations;

/// <summary>
/// How a prop takes part in the water.
/// Holds Water: a trough, barrel, well or basin with water standing inside its picture, from a water image the art
/// pipeline renders with the picture (Graphics\Props\Data\{name}_water.png).
/// Stands in Water: posts, rocks, reeds, a drowned tree. Where its base is in water the part under the surface is drawn
/// under the water, so the water tints it, and it follows the level as the water drains or fills.
/// Floats: barrels, logs, leaves. It sits in the water to its draft, bobs a little and sways with the current.
/// </summary>
public enum PropWater
{
    None,

    [Display(Name = "Holds Water")]
    HoldsWater,

    [Display(Name = "Stands in Water")]
    StandsInWater,

    Floats
}
