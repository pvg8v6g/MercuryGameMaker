namespace GameLibrary.Enumerations;

// when an arte's bonus (more damage, a sure crit) applies to a target
public enum ArteBonus
{
    None,
    TargetLowLife, // the target is under Bonus Life % of its Life
    UserLowLife, // the user is under Bonus Life % of their Life
    TargetHasState // the target holds any of the Bonus States
}
