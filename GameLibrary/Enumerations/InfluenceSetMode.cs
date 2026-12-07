using System.ComponentModel.DataAnnotations;

namespace GameLibrary.Enumerations;

/// <summary>How Set Influence changes an actor's influence: to a value, or only up to or down to it.</summary>
public enum InfluenceSetMode
{
    // exactly this value
    [Display(Name = "Set to")]
    Set,

    // raised to this value if it's lower (never below)
    [Display(Name = "At least")]
    AtLeast,

    // lowered to this value if it's higher (never above)
    [Display(Name = "At most")]
    AtMost
}
