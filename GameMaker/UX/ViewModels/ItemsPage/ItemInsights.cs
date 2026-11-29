using GameLibrary.Enumerations;
using GameLibrary.Models.Items;
using GameLibrary.Services.GameData;
using GameLibrary.Utilities.Collections;

namespace GameMaker.UX.ViewModels.ItemsPage;

/// <summary>
/// What the item pages say about an item in plain words: what a consumable does, what would stop it working, and who
/// drops or starts with any item.
/// </summary>
public static class ItemInsights
{
    #region Summary

    /// <summary>
    /// What the consumable does: "Heals the user 50 Life. Removes Poisoned. Costs 50."
    /// </summary>
    public static string Describe(Consumable item, IGameDataService data)
    {
        var parts = new List<string>();
        var who = Who(item.EffectScope);
        var life = data.GameSettings.LifeName;
        var mana = data.GameSettings.ManaName;

        if (item.ClearAllStates) parts.Add($"Clears every state off {who}, and gets the fallen up.");
        if (Revives(item, data)) parts.Add($"Gets {who} back up.");

        if (Amount(-item.HpDamage, -item.HpPercent, life) is { } heals) parts.Add($"Heals {who} {heals}.");
        if (Amount(item.HpDamage, item.HpPercent, life) is { } hurts) parts.Add($"Hurts {who} {hurts}.");
        if (Amount(-item.ManaDamage, -item.ManaPercent, mana) is { } gives) parts.Add($"Gives {who} {gives}.");
        if (Amount(item.ManaDamage, item.ManaPercent, mana) is { } drains) parts.Add($"Drains {drains} from {who}.");

        var incapacitated = Incapacitated(data);
        var removes = new List<string>();
        if (item.RemoveNegativeStates) removes.Add("every bad state");
        removes.AddRange(item.RemoveStates.Where(x => x != incapacitated).Select(x => data.States.ById(x)?.Name ?? "?"));
        if (removes.Count > 0) parts.Add($"Removes {string.Join(", ", removes)}.");

        if (item.AddStates.Count > 0)
        {
            var adds = item.AddStates.Select(x => (data.States.ById(x)?.Name ?? "?") + (item.StateChances.TryGetValue(x, out var chance) ? $" ({chance}%)" : ""));
            parts.Add($"Adds {string.Join(", ", adds)}.");
        }

        if (parts.Count == 0) parts.Add(item.ItemUse == ItemUse.None ? "It can't be used." : "It doesn't do anything yet.");

        parts.Add(item.ItemUse switch
        {
            ItemUse.BattleOnly => "Used in battle.",
            ItemUse.MenuOnly => "Used from the menu.",
            ItemUse.Anywhere => "Used in battle or from the menu.",
            _ => string.Empty
        });
        parts.Add(item.Cost > 0 ? $"Costs {item.Cost}." : "Can't be bought.");

        return string.Join(" ", parts.Where(x => x.Length > 0));
    }

    #endregion

    #region Problems

    public static IReadOnlyList<string> Problems(Consumable item, IGameDataService data)
    {
        var problems = new List<string>();
        if (item.ItemUse == ItemUse.None) return problems;

        var does = item.HpDamage != 0 || item.HpPercent != 0 || item.ManaDamage != 0 || item.ManaPercent != 0 || item.AddStates.Count > 0
                   || item.RemoveStates.Count > 0 || item.RemoveNegativeStates || item.ClearAllStates;
        if (!does) problems.Add("It can be used but doesn't do anything yet. Add an effect, start from a template, or set Can Be Used to Never.");

        var needsHitboxes = item.EffectScope is not (EffectScope.Self or EffectScope.Party);
        if (needsHitboxes && item.Hitboxes.Count == 0)
        {
            problems.Add("It targets fighters inside its hitboxes, but it has none, so it reaches nobody. Draw them on the Area & Look tab, or set Targets to Only the user.");
        }

        if (Revives(item, data) && item.EffectScope is EffectScope.Enemies or EffectScope.DeadEnemy)
        {
            problems.Add("It revives, but it targets enemies.");
        }

        return problems;
    }

    #endregion

    #region Used by

    /// <summary>
    /// The enemies that drop it and the fighters who start with it equipped, by name, or a line saying nobody does.
    /// </summary>
    public static string UsedBy(Item item, IGameDataService data)
    {
        var users = new List<string>();
        foreach (var fighter in data.Actors.Concat(data.Enemies))
        {
            if (fighter.Drops.FirstOrDefault(x => x.DropId == item.Guid) is { } drop) users.Add($"{fighter.Name} (drops it, {drop.DropPercent}%)");
            if (fighter.Equipment.Values.Any(x => x.Id == item.Guid)) users.Add($"{fighter.Name} (starts with it equipped)");
        }

        return users.Count == 0 ? "No enemy drops it and nobody starts with it." : string.Join(", ", users) + ".";
    }

    #endregion

    #region Words

    private static Guid? Incapacitated(IGameDataService data) => data.States.FirstOrDefault(x => x.Name == ItemFields.IncapacitatedName)?.Guid;

    private static bool Revives(Consumable item, IGameDataService data) => Incapacitated(data) is { } id && item.RemoveStates.Contains(id);

    // "50 Life", "30% of their Life", "50 + 30% of their Life", or null when there's none of it
    private static string? Amount(int flat, int percent, string stat)
    {
        flat = Math.Max(0, flat);
        percent = Math.Max(0, percent);
        if (flat == 0 && percent == 0) return null;
        if (percent == 0) return $"{flat} {stat}";
        return flat == 0 ? $"{percent}% of their {stat}" : $"{flat} + {percent}% of their {stat}";
    }

    private static string Who(EffectScope scope) => scope switch
    {
        EffectScope.Self => "the user",
        EffectScope.Allies => "allies in reach",
        EffectScope.Enemies => "enemies in reach",
        EffectScope.Party => "the whole party",
        EffectScope.All => "everyone in reach",
        EffectScope.AllNotDead => "everyone standing in reach",
        EffectScope.DeadAlly => "a fallen ally in reach",
        EffectScope.DeadEnemy => "a fallen enemy in reach",
        EffectScope.AllDead => "the fallen in reach",
        _ => "nobody"
    };

    #endregion
}
