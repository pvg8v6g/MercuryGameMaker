using System.ComponentModel.DataAnnotations;

namespace GameLibrary.Enumerations;

/// <summary>
/// What a brush stroke of the Terrain tool does to the ground.
/// </summary>
public enum TerrainBrush
{
    // to the level in the Height box, or up or down by it from where the stroke starts
    Ground,

    // the level where the stroke starts, carried on
    [Display(Name = "Same Level")]
    SameLevel,

    // an even way from the level where the stroke starts to the level where it ends
    Slope,

    // peaks of rock
    Cliffs,

    // the rock of what's already painted, leaving its height
    Rock,

    // back to flat ground at Level 0
    Erase
}
