using System.ComponentModel.DataAnnotations;

namespace GameLibrary.Enumerations;

// what Set Light does to whether the lights are lit
public enum LightSwitch
{
    [Display(Name = "Turn On")]
    TurnOn,
    [Display(Name = "Turn Off")]
    TurnOff,
    Toggle,
    [Display(Name = "Leave As Is")]
    Keep
}
