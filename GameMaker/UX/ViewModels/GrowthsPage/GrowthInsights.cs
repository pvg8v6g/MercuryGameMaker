using GameLibrary.Models.Growths;
using GameLibrary.Services.GameData;
using GameLibrary.Utilities.Collections;

namespace GameMaker.UX.ViewModels.GrowthsPage;

/// <summary>
/// What the Growths page says about a growth in plain words: where it starts and ends, the shape of the curve, and which
/// disciplines use it for which stat.
/// </summary>
public static class GrowthInsights
{
    public static string Describe(Growth growth, IGameDataService data)
    {
        if (growth.GrowthValues.Count == 0) return "No curve yet. Set where it starts and ends below, then press Make the Curve.";

        var cap = Math.Max(1, data.LevelCap);
        var start = At(growth, 1);
        var end = At(growth, cap);
        var middle = At(growth, Math.Max(1, (cap + 1) / 2));
        var straight = (start + end) / 2.0;

        var shape = end <= start ? "It doesn't grow."
            : middle > straight + ((end - start) * 0.05) ? "It grows fastest at low levels."
            : middle < straight - ((end - start) * 0.05) ? "It grows slowly at first and fastest near the cap."
            : "It grows steadily.";

        return $"{start} at level 1, {middle} at level {Math.Max(1, (cap + 1) / 2)} and {end} at level {cap}. {shape}";
    }

    public static IReadOnlyList<string> Problems(Growth growth, IGameDataService data)
    {
        if (growth.GrowthValues.Count == 0) return ["It has no values, so a stat that uses it never grows. Make the curve below."];

        var problems = new List<string>();
        var top = growth.GrowthValues.Keys.Max();
        if (top < data.LevelCap)
        {
            problems.Add($"It stops at level {top}, but the level cap is {data.LevelCap}, so the stat stops growing there. Make the curve again.");
        }

        var ordered = growth.GrowthValues.Where(x => x.Key >= 1).OrderBy(x => x.Key).ToArray();
        var drop = Enumerable.Range(1, Math.Max(0, ordered.Length - 1)).FirstOrDefault(i => ordered[i].Value < ordered[i - 1].Value);
        if (drop > 0) problems.Add($"It goes down at level {ordered[drop].Key}, so actors lose some of the stat when they reach it. Check the values below.");

        return problems;
    }

    public static string UsedBy(Growth growth, IGameDataService data)
    {
        var users = new List<string>();
        foreach (var discipline in data.Disciplines)
        {
            var stats = new List<string>();
            if (discipline.LifeGrowthGuid == growth.Guid) stats.Add(data.GameSettings.LifeName);
            if (discipline.ManaGrowthGuid == growth.Guid) stats.Add(data.GameSettings.ManaName);
            stats.AddRange(discipline.AttributeGrowths.Where(x => x.Value == growth.Guid).Select(x => data.Attributes.ById(x.Key)?.Name).OfType<string>());
            if (stats.Count > 0) users.Add($"{discipline.Name} ({string.Join(", ", stats)})");
        }

        return users.Count == 0 ? "No discipline uses it yet." : $"Used by {string.Join(", ", users)}.";
    }

    // the value at a level, or at the nearest level below it that has one
    public static int At(Growth growth, int level) =>
        growth.GrowthValues.Where(x => x.Key <= level).OrderByDescending(x => x.Key).Select(x => x.Value).DefaultIfEmpty(growth.GrowthValues.OrderBy(x => x.Key).First().Value).First();
}
