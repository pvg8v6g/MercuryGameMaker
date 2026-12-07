using GameLibrary.Enumerations;
using GameLibrary.Models.Actions;
using GameLibrary.Models.Conditions;
using GameLibrary.Models.Conversations;
using GameLibrary.Services.GameData;
using GameLibrary.Utilities.Collections;

namespace GameMaker.UX.ViewModels.ConversationsPage;

/// <summary>
/// What a conversation does in plain words, what would stop it working, and what plays it or checks it, for the card
/// at the top of the Conversations page.
/// </summary>
public static class ConversationInsights
{
    #region Describe

    public static string Describe(Conversation talk, IGameDataService data)
    {
        var owner = OwnerName(talk, data);
        var sentences = new List<string>();

        // who it belongs to and how it's played
        sentences.Add(talk.Kind switch
        {
            ConversationKind.Skit when talk.Mandatory => "A skit that plays by itself at the first safe moment once it's ready.",
            ConversationKind.Skit => "A skit, offered in the corner of the screen once it's ready; the player plays it with the skit key.",
            ConversationKind.Scene => "A scene, played by a Play Conversation action on a map or in another talk.",
            _ when owner is null => $"A {Kind(talk.Kind)} talk with no owner, so only a Play Conversation action plays it.",
            ConversationKind.Idle => $"One of {owner}'s idle lines, played when they have nothing new to say.",
            _ => $"{Possessive(owner)} {Kind(talk.Kind)} talk, played by talking to {owner}."
        });

        // when it's ready
        var when = new List<string>();
        if (talk.Conditions.Count > 0) when.Add(Count(talk.Conditions.Count, "condition") + " pass");
        var others = talk.Participants.Where(x => x != talk.Owner).Select(x => data.Actors.ById(x)?.Name).OfType<string>().ToList();
        if (others.Count > 0) when.Add($"{Join(others)} {(others.Count == 1 ? "is" : "are")} in the party");
        if (talk.Where.Mode != LocationRuleMode.Anywhere && talk.Where.Tags.Count > 0) when.Add($"the player is {talk.Where}");
        if (when.Count > 0) sentences.Add($"It's ready when {Join(when)}.");

        if (talk.Requirement.Count > 0)
        {
            sentences.Add(talk.RefuseActions.Count > 0
                ? $"Until its {Count(talk.Requirement.Count, "requirement")} {(talk.Requirement.Count == 1 ? "is" : "are")} met, {owner ?? "the speaker"} refuses instead."
                : $"It stays hidden until its {Count(talk.Requirement.Count, "requirement")} {(talk.Requirement.Count == 1 ? "is" : "are")} met.");
        }

        if (talk.ExpiryConditions.Count > 0) sentences.Add("It's gone for good once any of its expiry conditions pass.");

        sentences.Add(talk.Repeatable ? "It can play again after it's been seen." : "It plays once.");

        var all = PageActions.All(talk.Actions).ToList();
        var lines = all.OfType<DialogueAction>().Count();
        sentences.Add(all.Count == 0
            ? "It doesn't say anything yet."
            : $"It has {Count(lines, "dialogue block")} and {Count(all.Count - lines, "other action")}.");

        return string.Join(" ", sentences);
    }

    #endregion

    #region Problems

    public static IReadOnlyList<string> Problems(Conversation talk, IGameDataService data)
    {
        var problems = new List<string>();

        if (string.IsNullOrWhiteSpace(talk.Key))
        {
            problems.Add("It has no key, so nothing can play it or check whether it's been seen.");
        }
        else
        {
            if (talk.Key.Any(char.IsWhiteSpace)) problems.Add("Its key has a space in it. Keys are written in scripts and conditions, so use rusk_05_pits style names.");
            if (data.Conversations.Any(x => x != talk && string.Equals(x.Key, talk.Key, StringComparison.OrdinalIgnoreCase)))
                problems.Add($"Another conversation also has the key {talk.Key}, so only one of them can be played by it.");
        }

        if (talk.Owner is { } owner && data.Actors.ById(owner) is null) problems.Add("Its owner was deleted. Pick another one, or none for a scene.");
        if (talk.Participants.Any(x => data.Actors.ById(x) is null)) problems.Add("One of the people who must be in the party was deleted.");
        if (talk.Where.Mode != LocationRuleMode.Anywhere && talk.Where.Tags.Count == 0)
            problems.Add($"It says \"{talk.Where.Mode switch { LocationRuleMode.OnlyAt => "only at", _ => "never at" }}\" but names no location tags.");
        if (talk.Actions.Count == 0) problems.Add("The talk is empty: add a Dialogue block below.");
        if (talk.Kind == ConversationKind.Skit && talk.Owner is null && talk.Participants.Count == 0)
            problems.Add("A skit needs at least one person in it (an owner or someone who must be in the party), or it's always ready.");

        return problems;
    }

    #endregion

    #region Used by

    // what plays it (Play Conversation on map pages and in other talks) and what checks whether it's been seen
    public static string UsedBy(Conversation talk, IGameDataService data)
    {
        if (string.IsNullOrWhiteSpace(talk.Key)) return string.Empty;

        var key = talk.Key;
        var pages = data.GameMaps.SelectMany(x => x.Entities).SelectMany(x => x.Pages).ToList();
        var others = data.Conversations.Where(x => x != talk).ToList();

        var playedOnMaps = pages.Count(x => Plays(x.Actions, key));
        var playedInTalks = others.Count(x => Plays(x.Actions, key) || Plays(x.RefuseActions, key));
        var checkedBy = pages.Count(x => Checks(x.Conditions, key))
                        + others.Count(x => Checks(x.Conditions, key) || Checks(x.ExpiryConditions, key) || Checks(x.Requirement, key));

        var parts = new List<string>();
        if (playedOnMaps > 0) parts.Add($"played by {Count(playedOnMaps, "map page")}");
        if (playedInTalks > 0) parts.Add($"played from {Count(playedInTalks, "other conversation")}");
        if (checkedBy > 0) parts.Add($"checked as seen by {Count(checkedBy, "page or talk", "pages and talks")}");

        return parts.Count == 0
            ? "Nothing plays it by its key yet."
            : $"It's {Join(parts)}.";
    }

    private static bool Plays(IEnumerable<PageAction> actions, string key) =>
        PageActions.All(actions).OfType<PlayConversationAction>().Any(x =>
            x.FirstMatching ? x.Keys.Contains(key, StringComparer.OrdinalIgnoreCase) : string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase));

    private static bool Checks(IEnumerable<Condition> conditions, string key) =>
        conditions.OfType<SeenCondition>().Any(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase));

    #endregion

    #region Helpers

    public static string? OwnerName(Conversation talk, IGameDataService data) =>
        talk.Owner is { } owner ? data.Actors.ById(owner)?.Name ?? "(deleted actor)" : null;

    private static string Kind(ConversationKind kind) => kind.ToString().ToLowerInvariant();

    private static string Possessive(string name) => name.EndsWith('s') ? $"{name}'" : $"{name}'s";

    private static string Count(int count, string one, string? many = null) => $"{count} {(count == 1 ? one : many ?? one + "s")}";

    private static string Join(IReadOnlyList<string> parts) => parts.Count switch
    {
        0 => string.Empty,
        1 => parts[0],
        _ => $"{string.Join(", ", parts.Take(parts.Count - 1))} and {parts[^1]}"
    };

    #endregion
}
