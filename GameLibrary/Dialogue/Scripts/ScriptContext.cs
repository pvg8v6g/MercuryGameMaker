using GameLibrary.Models.Conversations;
using GameLibrary.Models.Fighter;
using GameLibrary.Models.Relationships;

namespace GameLibrary.Dialogue.Scripts;

/// <summary>
/// What a talk script is read and written against: the actors (speakers, owners, influence), the relationship
/// settings (tiers and the chapter variable), the talks already in the game (for keys a script mentions), and the
/// values a Dialogue block is checked with (faces and speakers). Values can be left out, which skips those checks.
/// </summary>
public sealed class ScriptContext(
    IReadOnlyList<Fighter> actors,
    RelationshipSettings relationships,
    IReadOnlyList<Conversation> conversations,
    IDialogueValues? values = null)
{
    #region Properties

    public IDialogueValues? Values => values;

    public IReadOnlyList<Conversation> Conversations => conversations;

    public string ChapterVariable => relationships.ChapterVariable is { Length: > 0 } name ? name : "chapter";

    #endregion

    #region Methods

    public Fighter? Actor(string name) =>
        actors.FirstOrDefault(x => x.Name.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase));

    public Fighter? Actor(Guid? id) => id is null ? null : actors.FirstOrDefault(x => x.Guid == id);

    // the actor's name now, so a renamed actor is written with its new name
    public string ActorName(Guid? id, string? saved) => Actor(id)?.Name ?? saved ?? "(no actor)";

    public bool HasInfluence(Guid actor) => relationships.Entries.Any(x => x.Actor == actor);

    // the tier's number (from 1 at the bottom) in whichever of the actor's tier lists has a tier by that name
    public int? TierIndex(Guid actor, string name)
    {
        foreach (var tiers in TierLists(actor))
        {
            var index = tiers.FindIndex(x => x.Name.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase));
            if (index >= 0) return index + 1;
        }
        return null;
    }

    public int TierCount(Guid actor) => TierLists(actor).FirstOrDefault()?.Count ?? 0;

    public string TierName(Guid? actor, int tier)
    {
        if (actor is { } id && TierLists(id).FirstOrDefault() is { } tiers && tier >= 1 && tier <= tiers.Count) return tiers[tier - 1].Name;
        return $"tier {tier}";
    }

    #endregion

    #region Private

    // the actor's own tiers first, then the sets a switch swaps in, each from the bottom up
    private IEnumerable<List<RelationshipTier>> TierLists(Guid actor)
    {
        if (relationships.Entries.FirstOrDefault(x => x.Actor == actor) is not { } entry) yield break;

        yield return [.. entry.Tiers.OrderBy(x => x.From)];
        foreach (var set in entry.TierSets) yield return [.. set.Tiers.OrderBy(x => x.From)];
    }

    #endregion
}
