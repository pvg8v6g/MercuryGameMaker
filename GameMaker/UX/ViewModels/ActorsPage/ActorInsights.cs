using GameLibrary.Models.Fighter;
using GameLibrary.Services.GameData;
using GameLibrary.Utilities.Collections;

namespace GameMaker.UX.ViewModels.ActorsPage;

/// <summary>
/// What the Actors page says about an actor in plain words: who it is when it joins, and what would stop it working.
/// </summary>
public static class ActorInsights
{
    public static string Describe(Fighter actor, IGameDataService data)
    {
        var discipline = data.Disciplines.ById(actor.DisciplineGuid)?.Name;
        var parts = new List<string> { $"Joins at level {actor.Level}{(discipline is null ? "" : " as " + Article(discipline))}." };

        var known = actor.LevelArtes.Where(x => x.Level <= actor.Level).Select(x => data.Artes.ById(x.ArteGuid)?.Name).OfType<string>().ToArray();
        var later = actor.LevelArtes.Where(x => x.Level > actor.Level && x.ArteGuid is not null).ToArray();
        if (known.Length > 0) parts.Add($"Knows {string.Join(", ", known)}.");
        if (later.Length > 0) parts.Add($"Learns {later.Length} more {(later.Length == 1 ? "arte" : "artes")} by level {later.Max(x => x.Level)}.");

        var worn = actor.Equipment.Values.Select(x => data.Equipment.ById(x.Id)?.Name).OfType<string>().ToArray();
        if (worn.Length > 0) parts.Add($"Wears {string.Join(", ", worn)}.");

        if (actor.StaticStats) parts.Add($"Fixed stats: {actor.MaxLife} {data.GameSettings.LifeName}, {actor.MaxMana} {data.GameSettings.ManaName}.");
        if (actor.LockEquipment) parts.Add("Its equipment can't be changed.");

        return string.Join(" ", parts);
    }

    public static IReadOnlyList<string> Problems(Fighter actor, IGameDataService data, string? game = null)
    {
        var problems = new List<string>();

        if (!actor.StaticStats && data.Disciplines.ById(actor.DisciplineGuid) is null)
        {
            problems.Add("It has no discipline, so its stats never grow. Pick one, or tick Fixed Stats.");
        }

        if (string.IsNullOrEmpty(actor.CharacterName)) problems.Add("It has no character image, so it can't be seen on maps or in battle. Pick one on the Look tab.");
        if (actor.Hitboxes.Values.All(x => x.Count == 0)) problems.Add("It has no hitboxes, so no arte can hit it. Draw them on the Look tab.");

        var weapon = actor.Equipment.GetValueOrDefault("Weapon")?.Id is { } id ? data.Equipment.ById(id) : null;
        var knowsOne = actor.LevelArtes.Any(x => x.Level <= actor.Level && x.ArteGuid is not null) || weapon?.Arte is not null;
        if (!knowsOne) problems.Add("It joins knowing no artes and its weapon has no attack arte, so it can't attack. Give it an arte at or below its starting level.");

        if (actor.LevelArtes.Any(x => x.ArteGuid is null)) problems.Add("One of its arte rows has no arte picked. Pick one or remove the row on the Artes tab.");
        if (actor.Equipment.Values.Any(x => x.Id is { } item && data.Equipment.ById(item) is null)) problems.Add("Some of its equipment was deleted. Pick something else on the Equipment tab.");

        // its dialogue faces: lines pick them by name, so each needs one of its own
        var unnamed = actor.FaceExpressions.Count(x => string.IsNullOrWhiteSpace(x.Name));
        if (unnamed > 0) problems.Add($"{unnamed} of its dialogue faces {(unnamed == 1 ? "has" : "have")} no name, so lines can only pick {(unnamed == 1 ? "it" : "them")} by number. Name {(unnamed == 1 ? "it" : "them")} on the Dialogue tab.");
        var twice = actor.FaceExpressions.Where(x => !string.IsNullOrWhiteSpace(x.Name)).GroupBy(x => x.Name.Trim(), StringComparer.OrdinalIgnoreCase).Where(x => x.Count() > 1).Select(x => x.Key).ToArray();
        if (twice.Length > 0) problems.Add($"Two of its dialogue faces share the name {string.Join(", ", twice.Select(x => $"\"{x}\""))}, so lines always get the first. Rename one on the Dialogue tab.");
        if (game is not null)
        {
            var missing = actor.FaceExpressions.Where(x => x.Image is not { Length: > 0 } image || !File.Exists(Path.Combine(game, image))).Select(x => x.Name).ToArray();
            if (missing.Length > 0) problems.Add($"The picture for {(missing.Length == 1 ? "its face" : "its faces")} {string.Join(", ", missing.Select(x => $"\"{x}\""))} can't be found, so no bust shows. Add the picture again on the Dialogue tab.");
        }

        return problems;
    }

    private static string Article(string word) => ("aeiouAEIOU".Contains(word[0]) ? "an " : "a ") + word;
}
