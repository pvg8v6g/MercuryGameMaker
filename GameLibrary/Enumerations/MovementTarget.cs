using System.ComponentModel.DataAnnotations;

namespace GameLibrary.Enumerations;

public enum MovementTarget
{
    [Display(Name = "Location")]
    Location = 0,

    [Display(Name = "Player")]
    Player = 1,

    [Display(Name = "Entity")]
    Entity = 2,

    // the entity whose route it is (a door, the stairs): Move Toward lines up next to it on the side the walker comes
    // from and faces it, Move Away gets away from it
    [Display(Name = "This Entity")]
    ThisEntity = 3
}
