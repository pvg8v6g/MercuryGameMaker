using System.Globalization;
using GameLibrary.Enumerations;
using GameLibrary.Models.Artes;
using GameLibrary.Models.Movements;
using GameLibrary.Services.GameData;
using GameLibrary.Utilities.Collections;

namespace GameMaker.UX.ViewModels.ArtesPage;

/// <summary>
/// What the Artes page says about an arte in plain words: a summary of what it does, the problems that would stop it
/// working in a battle, and who uses it.
/// </summary>
public static class ArteInsights
{
    #region Summary

    /// <summary>
    /// What the arte does in a sentence or two: "Hits enemies for 1.2x Power, 3 times. 30% chance of Burn. 20 mana,
    /// 1s cast, 3s cooldown."
    /// </summary>
    public static string Describe(Arte arte, IGameDataService data)
    {
        var ticks = TickedBy(arte, data);
        if (arte.EffectScope == EffectScope.Passive && ticks.Length == 0) return "A passive arte: it's never cast.";

        // a state's tick lands on its holder alone, with the numbers of whoever applied the state
        var who = ticks.Length > 0 ? "whoever holds " + string.Join(" or ", ticks.Select(x => x.Name)) : Who(arte.EffectScope);
        var parts = new List<string>();
        if (ticks.Length > 0) parts.Add("A state's tick, using the numbers of whoever applied the state.");

        var lead = arte.HpDamage switch
        {
            > 0 => $"Hits {who} for {Number(arte.HpDamage)}x Power",
            < 0 => $"Heals {who} for {Number(-arte.HpDamage)}x Power",
            _ => null
        };
        if (lead is not null && arte.Hits > 1) lead += $", {arte.Hits} times";
        if (arte.ManaDamage != 0)
        {
            var mana = arte.ManaDamage > 0 ? $"takes {arte.ManaDamage} mana" : $"gives {-arte.ManaDamage} mana";
            lead = lead is null ? $"{Capital(mana)} from {who}" : $"{lead}, and {mana}";
        }
        parts.Add(lead is null ? $"Lands on {who}." : lead + ".");

        if (arte.AddStates.Count > 0)
        {
            var states = arte.AddStates.Select(x => StateName(x, arte, data)).ToArray();
            parts.Add(arte.RandomState ? $"Adds one of {Join(states, "or")}." : $"Adds {Join(states, "and")}.");
        }

        var removes = new List<string>();
        if (arte.RemoveNegativeStates) removes.Add("every bad state");
        if (arte.RemovePositiveStates) removes.Add("every good state");
        removes.AddRange(arte.RemoveStates.Select(x => data.States.ById(x)?.Name ?? "?"));
        if (removes.Count > 0) parts.Add($"Removes {Join(removes, "and")}.");

        if (arte.UserStates.Count > 0) parts.Add($"Gives the user {Join([.. arte.UserStates.Select(x => data.States.ById(x)?.Name ?? "?")], "and")}.");
        if (arte.KnockBack > 0) parts.Add($"Knocks back {Tiles(arte.KnockBack)}.");
        if (arte.UserMove != ArteMove.None) parts.Add(Move(arte));
        if (arte.LifeSteal > 0) parts.Add($"Steals {arte.LifeSteal}% of the damage as Life.");
        if (arte.ManaGain != 0) parts.Add($"The user gets {arte.ManaGain} mana per target.");
        if (arte.BonusCondition != ArteBonus.None) parts.Add(Bonus(arte));
        if (arte.MissingLifeScaling != MissingLifeScaling.None)
        {
            parts.Add($"Up to {arte.MissingLifeBonus}% stronger the lower the {(arte.MissingLifeScaling == MissingLifeScaling.User ? "user's" : "target's")} Life.");
        }
        if (arte.TargetCooldown > 0) parts.Add($"Locks the targets' artes for {Seconds(arte.TargetCooldown)}.");
        if (arte.BreaksCast) parts.Add("Breaks casts.");
        if (arte.Projectiles.Count > 0) parts.Add(arte.Projectiles.Count == 1 ? "Fires a projectile." : $"Fires {arte.Projectiles.Count} projectiles.");

        var costs = new List<string> { arte.Cost > 0 ? $"{arte.Cost} mana" : "free" };
        costs.Add(arte.CastTime > 0 ? $"{Seconds(arte.CastTime)} cast" : "instant");
        if (arte.Cooldown > 0) costs.Add($"{Seconds(arte.Cooldown)} cooldown");
        if (arte.UserLifeBelow > 0) costs.Add($"only below {arte.UserLifeBelow}% Life");
        parts.Add(Capital(string.Join(", ", costs)) + ".");

        return string.Join(" ", parts);
    }

    #endregion

    #region Problems

    /// <summary>
    /// What would stop the arte working as meant, each in a sentence that says how to fix it.
    /// </summary>
    public static IReadOnlyList<string> Problems(Arte arte, IGameDataService data)
    {
        var problems = new List<string>();
        if (arte.EffectScope == EffectScope.Passive) return problems;

        // a state's tick lands on the holder alone: it needs no hitboxes and its targets don't matter
        var isTick = TickedBy(arte, data).Length > 0;

        var hitboxes = arte.Hitboxes.Count + arte.HitboxesLeft.Count + arte.HitboxesRight.Count + arte.HitboxesUp.Count;
        var needsHitboxes = arte.EffectScope is not (EffectScope.Self or EffectScope.Party);
        var activated = data.Artes.Any(x => x.Projectiles.Any(p => ArteRoutes.Activated(ArteRoutes.Of(p).SelectMany(r => r.Route)).Contains(arte.Guid)));
        if (arte.ArteUse == ItemUse.None && !isTick && !activated)
        {
            problems.Add("It can't be used and nothing activates it yet. If it's a state's tick, pick it as that state's Tick Arte on the States page (it then lands on the holder only).");
        }
        else if (needsHitboxes && !isTick && hitboxes == 0 && arte.Projectiles.Count == 0)
        {
            problems.Add("It has no hitboxes and no projectiles, so it can't reach anyone. Draw where it lands on the Area & Look tab, or add a projectile.");
        }

        if (!DoesAnything(arte))
        {
            problems.Add("It doesn't do anything yet. Add an effect, or start from a template.");
        }

        if (arte.BonusCondition == ArteBonus.TargetHasState && arte.BonusStates.Count == 0)
        {
            problems.Add("The bonus is for targets with a state, but no Bonus States are ticked, so nobody gets it.");
        }

        if (arte.BonusRequired && arte.BonusCondition == ArteBonus.None)
        {
            problems.Add("It only lands with the bonus, but there's no bonus, so it never lands.");
        }

        foreach (var projectile in arte.Projectiles)
        {
            var lands = projectile.DetonateOnContact != ContactTarget.None || projectile.DetonateAtRouteEnd
                        || ArteRoutes.Of(projectile).SelectMany(x => x.Route).Any(x => x is DetonateMovement or HitMovement);
            if (!lands) problems.Add($"The projectile \"{projectile.Name}\" never lands: give it a Detonate or Hit step, or make it go off on contact.");
        }

        if (ArteChains.IsCutOff(arte, id => data.Artes.ById(id)))
        {
            problems.Add($"Its chain of projectiles goes more than {ArteChains.MaxDepth} deep (projectiles activating artes that fire projectiles). The battle stops there, so the last artes in the chain won't do anything.");
        }

        return problems;
    }

    // whether it changes anything about anyone when it lands
    private static bool DoesAnything(Arte arte) =>
        arte.HpDamage != 0 || arte.ManaDamage != 0 || arte.AddStates.Count > 0 || arte.RemoveStates.Count > 0 || arte.RemoveNegativeStates
        || arte.RemovePositiveStates || arte.UserStates.Count > 0 || arte.KnockBack > 0 || arte.UserMove != ArteMove.None || arte.TargetCooldown > 0
        || arte.BreaksCast || arte.Threat != 0 || arte.ManaGain != 0 || arte.Projectiles.Count > 0;

    #endregion

    #region Used by

    /// <summary>
    /// Every actor, enemy and arte that uses it, by name ("Tavren (level 5), Slime, Chain Lightning"), or a line saying
    /// nothing does yet.
    /// </summary>
    public static string UsedBy(Arte arte, IGameDataService data)
    {
        var users = new List<string>();
        users.AddRange(TickedBy(arte, data).Select(x => $"{x.Name} (state, ticks it)"));
        foreach (var fighter in data.Actors.Concat(data.Enemies))
        {
            var level = fighter.LevelArtes.Where(x => x.ArteGuid == arte.Guid).Select(x => (int?) x.Level).Min();
            if (level is { } learned) users.Add($"{fighter.Name} (level {learned})");
            else if (fighter.Artes.Contains(arte.Guid) || fighter.ConditionalArtes.Any(x => x.ArteGuid == arte.Guid)) users.Add(fighter.Name);
        }

        foreach (var other in data.Artes)
        {
            if (ReferenceEquals(other, arte)) continue;
            if (other.Projectiles.Any(p => ArteRoutes.Activated(ArteRoutes.Of(p).SelectMany(r => r.Route)).Contains(arte.Guid))) users.Add($"{other.Name} (arte)");
        }

        return users.Count == 0 ? "Nobody uses it yet." : "Used by " + string.Join(", ", users) + ".";
    }

    #endregion

    // the states that activate it every tick
    private static GameLibrary.Models.States.State[] TickedBy(Arte arte, IGameDataService data) => [.. data.States.Where(x => x.TickArte == arte.Guid)];

    #region Words

    private static string Who(EffectScope scope) => scope switch
    {
        EffectScope.Enemies => "enemies",
        EffectScope.Allies => "allies",
        EffectScope.Self => "the user",
        EffectScope.Party => "the whole party",
        EffectScope.All => "everyone",
        EffectScope.AllNotDead => "everyone standing",
        EffectScope.DeadAlly => "fallen allies",
        EffectScope.DeadEnemy => "fallen enemies",
        EffectScope.AllDead => "the fallen",
        _ => "nobody"
    };

    private static string StateName(Guid id, Arte arte, IGameDataService data)
    {
        var name = data.States.ById(id)?.Name ?? "?";
        return arte.StateChances.TryGetValue(id, out var chance) ? $"{name} ({chance}%)" : name;
    }

    private static string Move(Arte arte) => arte.UserMove switch
    {
        ArteMove.Forward => $"Lunges the user forward {Tiles(arte.MoveTiles)}.",
        ArteMove.Back => $"Leaps the user back {Tiles(arte.MoveTiles)} first.",
        ArteMove.BehindTarget => $"Slips the user behind a target within {Tiles(arte.MoveTiles)} first.",
        ArteMove.ToTarget => $"Leaps the user to a target within {Tiles(arte.MoveTiles)} first.",
        _ => $"Leaps the user to a hurt ally within {Tiles(arte.MoveTiles)} first."
    };

    private static string Bonus(Arte arte)
    {
        var who = arte.BonusCondition switch
        {
            ArteBonus.TargetLowLife => $"targets under {arte.BonusLifePercent}% Life",
            ArteBonus.UserLowLife => $"everyone while the user is under {arte.BonusLifePercent}% Life",
            _ => "targets with a Bonus State"
        };
        var what = new List<string>();
        if (Math.Abs(arte.BonusDamage - 1) > 0.001) what.Add($"does {Number(arte.BonusDamage)}x");
        if (arte.BonusCrits) what.Add("always crits");
        var sentence = what.Count == 0 ? $"Picks out {who}" : $"{Capital(string.Join(" and ", what))} to {who}";
        return sentence + (arte.BonusRequired ? ", and lands on nobody else." : ".");
    }

    private static string Tiles(int tiles) => tiles == 1 ? "1 tile" : $"{tiles} tiles";

    private static string Seconds(int updates) => Number(updates / 60.0) + "s";

    private static string Number(double value) => Math.Round(value, 2).ToString(CultureInfo.InvariantCulture);

    private static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    private static string Join(IReadOnlyList<string> items, string last) => items.Count switch
    {
        0 => string.Empty,
        1 => items[0],
        _ => string.Join(", ", items.Take(items.Count - 1)) + $" {last} " + items[^1]
    };

    #endregion
}
