using System.ComponentModel.DataAnnotations;

namespace GameLibrary.Enumerations;

// which side of the window the speaker's bust stands on
public enum DialogueFaceSide
{
    [Display(Name = "Left")]
    Left = 0,

    [Display(Name = "Right")]
    Right = 1,

    // speakers swap sides as the talk goes back and forth
    [Display(Name = "Alternate")]
    Alternate = 2
}
