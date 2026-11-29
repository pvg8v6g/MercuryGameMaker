using GameLibrary.Models;
using GameLibrary.Models.Disciplines;
using GameLibrary.Models.Growths;
using GameLibrary.Services.GameData;
using GameLibrary.Utilities.Collections;

namespace GameMaker.UX.ViewModels.DisciplinesPage;

/// <summary>
/// What the Disciplines page says about a discipline in plain words: how its stats grow from level 1 to the level cap,
/// the stats with no growth, and who uses it.
/// </summary>
public static class DisciplineInsights
{
    public static string Describe(Discipline discipline, IGameDataService data)
    {
        var cap = Math.Max(1, data.LevelCap);
        var grown = Stats(discipline, data)
            .Select(x => (x.name, growth: data.Growths.ById(x.growth)))
            .Where(x => x.growth is { GrowthValues.Count: > 0 })
            .Select(x => $"{x.name} {At(x.growth!, 1)} to {At(x.growth!, cap)}")
            .ToArray();

        return grown.Length == 0
            ? "No stat grows yet: pick a growth for each one below."
            : $"From level 1 to {cap}: {string.Join(", ", grown)}.";
    }

    public static IReadOnlyList<string> Problems(Discipline discipline, IGameDataService data)
    {
        var missing = Stats(discipline, data).Where(x => data.Growths.ById(x.growth) is not { GrowthValues.Count: > 0 }).Select(x => x.name).ToArray();
        return missing.Length == 0
            ? []
            : [$"{string.Join(", ", missing)} {(missing.Length == 1 ? "has" : "have")} no growth, so {(missing.Length == 1 ? "it stays" : "they stay")} where it started for this discipline's actors. Pick a growth for {(missing.Length == 1 ? "it" : "each")}."];
    }

    public static string UsedBy(Discipline discipline, IGameDataService data)
    {
        var users = data.Actors.Where(x => x.DisciplineGuid == discipline.Guid).Select(x => x.Name).ToList();
        users.AddRange(data.Equipment.Where(x => x.Disciplines.Contains(discipline.Guid)).Select(x => $"{x.Name} (equipment)"));
        return users.Count == 0 ? "No actor has this discipline yet." : $"Used by {string.Join(", ", users)}.";
    }

    // Life, Mana and every attribute, with the growth the discipline gives each (empty for none)
    private static IEnumerable<(string name, Guid growth)> Stats(Discipline discipline, IGameDataService data)
    {
        yield return (data.GameSettings.LifeName, discipline.LifeGrowthGuid);
        yield return (data.GameSettings.ManaName, discipline.ManaGrowthGuid);
        foreach (BaseModel attribute in data.Attributes) yield return (attribute.Name, discipline.AttributeGrowths.GetValueOrDefault(attribute.Guid));
    }

    // the growth's value at a level, or at the nearest level below it that has one
    private static int At(Growth growth, int level) =>
        growth.GrowthValues.Where(x => x.Key <= level).OrderByDescending(x => x.Key).Select(x => x.Value).DefaultIfEmpty(growth.GrowthValues.OrderBy(x => x.Key).First().Value).First();
}
