using GameLibrary.Models.Troops;
using GameLibrary.Services.GameData;
using GameLibrary.Utilities;
using GameLibrary.Utilities.Collections;

namespace GameMaker.UX.ViewModels.TroopsPage;

/// <summary>
/// What the Troops page says about a troop in plain words: who's in it and where it's fought, and what would stop the
/// battle starting the way it's set up.
/// </summary>
public static class TroopInsights
{
    public static string Describe(Troop troop, IGameDataService data)
    {
        var enemies = troop.Enemies.Select(x => data.Enemies.ById(x.EnemyGuid)).OfType<GameLibrary.Models.Fighter.Fighter>().ToArray();
        var parts = new List<string>();

        if (enemies.Length == 0) parts.Add("No enemies yet.");
        else
        {
            var counted = enemies.GroupBy(x => x.Name).Select(x => x.Count() == 1 ? x.Key : $"{x.Key} x{x.Count()}");
            parts.Add($"{enemies.Length} {(enemies.Length == 1 ? "enemy" : "enemies")}: {string.Join(", ", counted)}.");
        }

        var map = data.GameMaps.FirstOrDefault(x => x.Guid == troop.BattleMapId)?.Name;
        if (map is not null) parts.Add($"Fought on {map}.");

        var rules = new List<string>();
        if (!troop.CanRun) rules.Add("the party can't run");
        if (troop.CanLose) rules.Add("losing doesn't end the game");
        if (rules.Count > 0) parts.Add(char.ToUpperInvariant(rules[0][0]) + string.Join(", and ", rules)[1..] + ".");

        if (enemies.Length > 0)
        {
            parts.Add($"Beating it gives {enemies.Sum(x => x.Experience)} experience and {enemies.Sum(x => x.MonetaryValue)} {data.GameSettings.MoneyName}.");
        }

        if (troop.Bgm?.Name is { Length: > 0 } music) parts.Add($"Plays {music}.");
        if (troop.Transition is { } transition) parts.Add($"Starts with {transition.GetDisplayName()} instead of the game's transition.");
        return string.Join(" ", parts);
    }

    /// <summary>
    /// What would stop the battle working, on top of the spawn warnings the page already works out.
    /// </summary>
    public static IReadOnlyList<string> Problems(Troop troop, IGameDataService data, string spawnWarning)
    {
        var problems = new List<string>();
        if (troop.Enemies.Count == 0) problems.Add("It has no enemies, so the battle would be won at once. Add some in the Enemies list.");
        if (troop.Enemies.Any(x => data.Enemies.ById(x.EnemyGuid) is null)) problems.Add("One of its enemies was deleted. Remove it from the Enemies list.");
        if (troop.BattleMapId is null || data.GameMaps.All(x => x.Guid != troop.BattleMapId)) problems.Add("It has no battle map to be fought on. Pick one above the arena.");

        problems.AddRange(spawnWarning.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries));
        return problems;
    }
}
