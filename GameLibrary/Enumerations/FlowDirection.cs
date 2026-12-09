using System.ComponentModel.DataAnnotations;

namespace GameLibrary.Enumerations;

/// <summary>
/// Which way the water in a water area runs. None is still water (a lake, a pool).
/// </summary>
public enum FlowDirection
{
    None,
    North,

    [Display(Name = "North East")]
    NorthEast,
    East,

    [Display(Name = "South East")]
    SouthEast,
    South,

    [Display(Name = "South West")]
    SouthWest,
    West,

    [Display(Name = "North West")]
    NorthWest
}
