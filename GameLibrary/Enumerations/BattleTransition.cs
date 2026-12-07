using System.ComponentModel.DataAnnotations;

namespace GameLibrary.Enumerations;

/// <summary>
/// How the screen goes when a battle starts (GameSettings.BattleTransition, or a troop's own). Every one starts from
/// where the party and the enemy touched, and ends on black before the battle fades in.
/// </summary>
public enum BattleTransition
{
    // the screen cracks out from the touch, then breaks into shards that fall away
    [Display(Name = "Shatter")]
    Shatter,

    // a bright yellow lens flare blooms where they touched and the screen zooms into it
    [Display(Name = "Sun Flare")]
    SunFlare,

    // the screen twists around the touch and is drawn into it
    [Display(Name = "Swirl")]
    Swirl,

    // big square pixels spread out from the touch and grow until the screen is gone
    [Display(Name = "Mosaic")]
    Mosaic,

    // the screen rushes into the touch in a blur
    [Display(Name = "Zoom Blur")]
    ZoomBlur,

    // a bright cut flashes through the touch and the two halves slide apart
    [Display(Name = "Slash")]
    Slash,

    // black ink spreads from the touch with a wobbling edge
    [Display(Name = "Ink Bleed")]
    InkBleed,

    // a plain fade to black
    [Display(Name = "Fade")]
    Fade
}
