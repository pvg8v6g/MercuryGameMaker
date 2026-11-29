using GameLibrary.Models.Fighter;
using GameLibrary.Services.GameData;
using Attribute = GameLibrary.Models.Attributes.Attribute;

namespace GameMaker.UX.ViewModels.ElementsPage;

/// <summary>
/// What the Elements page says about an element in plain words: which artes deal it, who is weak to it or resists it,
/// and what changes those rates. The battle adds up every element an arte has: each one's rate minus 100%, on top of
/// 100% (see HitCalculator.ElementRate in the engine).
/// </summary>
public static class ElementInsights
{
    public static string Describe(Attribute element, IGameDataService data)
    {
        var parts = new List<string>();

        var artes = data.Artes.Where(x => x.Elements.Contains(element.Guid)).Select(x => x.Name).ToArray();
        parts.Add(artes.Length == 0 ? "No arte deals it yet." : $"Dealt by {artes.Length} {(artes.Length == 1 ? "arte" : "artes")}: {List(artes)}.");

        var rated = Fighters(data).Select(x => (x.Name, rate: x.Elements.GetValueOrDefault(element.Guid, 100))).Where(x => x.rate != 100).ToArray();
        if (rated.Length == 0) parts.Add("Every fighter takes it normally.");
        Add(parts, "Weak to it", rated.Where(x => x.rate > 100));
        Add(parts, "Resist it", rated.Where(x => x.rate is > 0 and < 100));
        Add(parts, "Immune to it", rated.Where(x => x.rate == 0));
        Add(parts, "Healed by it", rated.Where(x => x.rate < 0));

        return string.Join(" ", parts);
    }

    public static IReadOnlyList<string> Problems(Attribute element, IGameDataService data)
    {
        var problems = new List<string>();
        if (string.IsNullOrWhiteSpace(element.Name)) problems.Add("It has no name, so it can't be told apart in the element lists. Name it above.");
        else if (data.Elements.Any(x => x != element && x.Name == element.Name)) problems.Add($"Another element is also called {element.Name}, so the two can't be told apart in the element lists. Rename one.");

        if (!data.Artes.Any(x => x.Elements.Contains(element.Guid))) problems.Add("No arte deals it, so the rates set for it never matter. Tick it under an arte's Elements on the Artes page.");
        return problems;
    }

    public static string UsedBy(Attribute element, IGameDataService data)
    {
        var users = data.Equipment.Where(x => x.ElementResist.GetValueOrDefault(element.Guid, 100) != 100).Select(x => $"{x.Name} (equipment, {Change(x.ElementResist[element.Guid])})").ToList();
        users.AddRange(data.States.Where(x => x.ElementChanges.GetValueOrDefault(element.Guid, 100) != 100).Select(x => $"{x.Name} (state, {Change(x.ElementChanges[element.Guid])})"));
        return users.Count == 0 ? "No equipment or state changes its rate." : $"Rates changed by {List(users)}.";
    }

    // the actors, then the enemies: the fighters with a rate of their own (the Rates list on the page)
    public static IEnumerable<(Fighter fighter, string kind)> Rated(IGameDataService data) =>
        data.Actors.Select(x => (x, "Actor")).Concat(data.Enemies.Select(x => (x, "Enemy")));

    private static IEnumerable<Fighter> Fighters(IGameDataService data) => data.Actors.Concat(data.Enemies);

    // equipment and states store the rate they set: 100% changes nothing, 50% takes 50 points off the wearer's rate
    private static string Change(int rate) => rate > 100 ? $"+{rate - 100}%" : $"{rate - 100}%";

    private static void Add(List<string> parts, string label, IEnumerable<(string name, int rate)> fighters)
    {
        var named = fighters.Select(x => $"{x.name} ({x.rate}%)").ToArray();
        if (named.Length > 0) parts.Add($"{label}: {List(named)}.");
    }

    private static string List(IReadOnlyList<string> names, int most = 6) =>
        names.Count <= most ? string.Join(", ", names) : $"{string.Join(", ", names.Take(most))} and {names.Count - most} more";
}
