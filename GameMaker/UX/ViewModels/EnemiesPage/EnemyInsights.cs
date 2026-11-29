using GameLibrary.Models.Fighter;
using GameLibrary.Services.GameData;
using GameLibrary.Utilities.Collections;

namespace GameMaker.UX.ViewModels.EnemiesPage;

/// <summary>
/// What the Enemies page says about an enemy in plain words: what it is, what would stop it working in a battle, and
/// which troops it's in.
/// </summary>
public static class EnemyInsights
{
    public static string Describe(Fighter enemy, IGameDataService data)
    {
        var settings = data.GameSettings;
        var parts = new List<string>
        {
            $"{(enemy.Boss ? "A level " + enemy.Level + " boss" : "A level " + enemy.Level + " enemy")} with {enemy.MaxLife} {settings.LifeName} and {enemy.MaxMana} {settings.ManaName}."
        };

        var artes = Artes(enemy, data);
        parts.Add(artes.Count switch
        {
            0 => "It knows no artes.",
            1 => $"It uses {artes[0]}.",
            _ => $"It uses {string.Join(", ", artes.Take(artes.Count - 1))} and {artes[^1]}."
        });

        var ways = new List<string>();
        if (enemy.Healer) ways.Add("heals its allies first");
        if (enemy.Flanks) ways.Add("flanks");
        if (enemy.FleeDanger) ways.Add("backs away from casters");
        if (ways.Count > 0) parts.Add($"It {string.Join(", ", ways)}.");

        if (enemy.States.Count > 0) parts.Add($"Starts with {string.Join(", ", enemy.States.Select(x => data.States.ById(x)?.Name ?? "?"))}.");

        parts.Add($"Beating it gives {enemy.Experience} experience and {enemy.MonetaryValue} {settings.MoneyName}.");

        var drops = enemy.Drops.Select(x => $"{Item(x.DropId, data) ?? "a missing item"} ({x.DropPercent}%)").ToArray();
        if (drops.Length > 0) parts.Add($"Drops {string.Join(", ", drops)}.");

        return string.Join(" ", parts);
    }

    public static IReadOnlyList<string> Problems(Fighter enemy, IGameDataService data)
    {
        var problems = new List<string>();

        if (string.IsNullOrEmpty(enemy.CharacterName)) problems.Add("It has no character image, so it can't be seen in battle. Pick one on the Look tab.");
        if (enemy.Hitboxes.Values.All(x => x.Count == 0)) problems.Add("It has no hitboxes, so no arte can hit it. Draw them on the Look tab.");
        if (Artes(enemy, data).Count == 0) problems.Add("It knows no artes, so it can't attack. Add one on the Artes tab.");
        if (enemy.ConditionalArtes.Any(x => x.ArteGuid is { } id && data.Artes.ById(id) is null)) problems.Add("One of its artes was deleted. Remove it on the Artes tab.");
        if (enemy.Drops.Any(x => Item(x.DropId, data) is null)) problems.Add("One of its drops was deleted. Remove it on the Drops tab.");

        return problems;
    }

    public static string UsedBy(Fighter enemy, IGameDataService data)
    {
        var troops = data.Troops.Where(x => x.Enemies.Any(e => e.EnemyGuid == enemy.Guid)).Select(x => x.Name).ToArray();
        return troops.Length == 0 ? "It isn't in any troop yet, so it never shows up in a battle." : $"In the troops {string.Join(", ", troops)}.";
    }

    // the names of the artes it can use, learned or not
    private static List<string> Artes(Fighter enemy, IGameDataService data) =>
    [
        .. enemy.Artes.Concat(enemy.ConditionalArtes.Select(x => x.ArteGuid).OfType<Guid>()).Distinct()
            .Select(x => data.Artes.ById(x)?.Name).OfType<string>()
    ];

    private static string? Item(Guid id, IGameDataService data) =>
        data.Consumables.ById(id)?.Name ?? data.Equipment.ById(id)?.Name ?? data.Ingredients.ById(id)?.Name ?? data.Materials.ById(id)?.Name;
}
