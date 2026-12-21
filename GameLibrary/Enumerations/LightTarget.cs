using System.ComponentModel.DataAnnotations;

namespace GameLibrary.Enumerations;

// what Set Light changes: the lights on a map with a name (and the lights of props with that name), or the light the
// party's leader carries (a lantern in a cave)
public enum LightTarget
{
    [Display(Name = "Named Lights")]
    Named,
    [Display(Name = "Leader's Lantern")]
    Leader
}
