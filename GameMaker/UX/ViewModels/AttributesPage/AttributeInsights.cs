using GameLibrary.Services.GameData;
using Attribute = GameLibrary.Models.Attributes.Attribute;

namespace GameMaker.UX.ViewModels.AttributesPage;

/// <summary>
/// A job the battle gives an attribute, found by its exact name: Name is what the attribute must be called, Meaning
/// what it does, Missing what happens when no attribute has that name (the battle reads it as 0).
/// </summary>
public sealed record BattleRole(string Name, string Meaning, string Missing);

/// <summary>
/// One of the battle's jobs as the Attributes page lists them: whether an attribute fills it, and whether that's the
/// attribute on show.
/// </summary>
public sealed class BattleRoleRow(BattleRole role, bool filled, bool isThis)
{
    public string Name => role.Name;

    public string Meaning => char.ToUpperInvariant(role.Meaning[0]) + role.Meaning[1..] + ".";

    public string Status => isThis ? "This attribute." : filled ? "Set." : $"No attribute has this name, so {role.Missing}.";

    public string Glyph => isThis ? "" : filled ? "" : "";
}

/// <summary>
/// What the Attributes page says about an attribute in plain words: the job the battle gives it (if any), who grows it
/// or changes it, and what stops it counting.
/// </summary>
public static class AttributeInsights
{
    // the names the battle formulas read, as GameEngine.Battle.BattleAttributes has them. Keep the two the same
    public static IReadOnlyList<BattleRole> Roles { get; } =
    [
        new("Power", "how hard its artes hit and how much they heal", "every arte does nothing"),
        new("Defense", "how much of an attacker's Power it shrugs off", "hits are never lessened"),
        new("Accuracy", "how often its attacks land, against the target's Evasion", "attacks against anything with Evasion nearly always miss"),
        new("Evasion", "how often it dodges, against the attacker's Accuracy", "nothing ever dodges"),
        new("Critical", "how often its hits are critical", "no hit is ever critical"),
        new("Concentration", "how much damage it can take while casting before the cast breaks", "any hit breaks a cast")
    ];

    public static IReadOnlyList<BattleRoleRow> Rows(Attribute? shown, IGameDataService data) =>
        Roles.Select(x => new BattleRoleRow(x, data.Attributes.Any(a => a.Name == x.Name), shown?.Name == x.Name)).ToArray();

    public static string Describe(Attribute attribute, IGameDataService data)
    {
        var parts = new List<string>();
        var role = Roles.FirstOrDefault(x => x.Name == attribute.Name);
        parts.Add(role is null
            ? "No battle formula reads it, so it does nothing in battle. Give it one of the names below to give it a job."
            : $"In battle this is {role.Name}: {role.Meaning}.");

        var grown = data.Disciplines.Count(x => x.AttributeGrowths.GetValueOrDefault(attribute.Guid) != Guid.Empty);
        if (data.Disciplines.Count > 0) parts.Add(grown == data.Disciplines.Count ? "Every discipline grows it." : $"{grown} of {data.Disciplines.Count} disciplines grow it.");

        return string.Join(" ", parts);
    }

    public static IReadOnlyList<string> Problems(Attribute attribute, IGameDataService data)
    {
        var problems = new List<string>();
        if (string.IsNullOrWhiteSpace(attribute.Name)) return ["It has no name. Name it above."];

        // the battle wants the exact spelling
        if (Roles.FirstOrDefault(x => x.Name != attribute.Name && string.Equals(x.Name, attribute.Name.Trim(), StringComparison.OrdinalIgnoreCase)) is { } near)
        {
            problems.Add($"The battle looks for \"{near.Name}\" spelled exactly like that, so this one doesn't count. Rename it {near.Name}.");
        }

        // the battle reads the first attribute with a name
        var first = data.Attributes.First(x => x.Name == attribute.Name);
        if (first != attribute) problems.Add($"{first.Name} is above it in the list with the same name, and only the first one counts. Rename or delete one.");

        if (Roles.Any(x => x.Name == attribute.Name) && data.Disciplines.Count > 0 && data.Disciplines.All(x => x.AttributeGrowths.GetValueOrDefault(attribute.Guid) == Guid.Empty))
        {
            problems.Add("No discipline grows it, so actors only have what their equipment gives them. Pick a growth for it on the Disciplines page.");
        }

        return problems;
    }

    public static string UsedBy(Attribute attribute, IGameDataService data)
    {
        var users = data.Disciplines.Where(x => x.AttributeGrowths.GetValueOrDefault(attribute.Guid) != Guid.Empty).Select(x => $"{x.Name} (discipline)").ToList();
        users.AddRange(data.Equipment.Where(x => x.AttributeStats.GetValueOrDefault(attribute.Guid) != 0).Select(x => $"{x.Name} (equipment)"));
        users.AddRange(data.States.Where(x => x.AttributeChanges.GetValueOrDefault(attribute.Guid) != 0 || x.AttributePercents.GetValueOrDefault(attribute.Guid) != 0).Select(x => $"{x.Name} (state)"));

        if (users.Count == 0) return "Nothing grows or changes it yet.";
        return users.Count <= 8 ? $"Used by {string.Join(", ", users)}." : $"Used by {string.Join(", ", users.Take(8))} and {users.Count - 8} more.";
    }
}
