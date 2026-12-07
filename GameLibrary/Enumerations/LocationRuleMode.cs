using System.ComponentModel.DataAnnotations;

namespace GameLibrary.Enumerations;

/// <summary>Where a conversation can happen (DialogueSystem.md 3.4).</summary>
public enum LocationRuleMode
{
    // wherever the player is
    [Display(Name = "Anywhere")]
    Anywhere,

    // only where one of the tags is on
    [Display(Name = "Only at")]
    OnlyAt,

    // only where none of the tags is on
    [Display(Name = "Never at")]
    NeverAt
}
