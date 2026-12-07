using System.ComponentModel.DataAnnotations;

namespace GameLibrary.Enumerations;

// where the dialogue window sits on the screen
public enum DialoguePosition
{
    [Display(Name = "Bottom")]
    Bottom = 0,

    [Display(Name = "Middle")]
    Middle = 1,

    [Display(Name = "Top")]
    Top = 2
}
