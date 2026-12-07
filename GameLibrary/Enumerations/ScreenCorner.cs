using System.ComponentModel.DataAnnotations;

namespace GameLibrary.Enumerations;

/// <summary>A corner of the game's screen, for small panels such as the skit prompt.</summary>
public enum ScreenCorner
{
    [Display(Name = "Top left")]
    TopLeft,

    [Display(Name = "Top right")]
    TopRight,

    [Display(Name = "Bottom left")]
    BottomLeft,

    [Display(Name = "Bottom right")]
    BottomRight
}
