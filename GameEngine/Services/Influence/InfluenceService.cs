using GameEngine.Services.GameState;
using GameLibrary.Enumerations;
using GameLibrary.Models.Relationships;
using GameLibrary.Services.GameData;

namespace GameEngine.Services.Influence;

/// <summary>An actor's influence moved: by how much (after the range kept it in), and whether to show the note.</summary>
public sealed record InfluenceChange(Guid Actor, int Change, bool ShowNote);

/// <summary>
/// Influence (DialogueSystem.md 5): reads and changes how each actor feels about the player. A value starts at the
/// actor's Start the first time it's needed, is kept inside the actor's range, and burns the bridge (sets the burn
/// switch for good) whenever it reaches the burn point. Actors not in the relationship settings have no influence.
/// Runs on the game loop.
/// </summary>
public class InfluenceService(IGameDataService gameDataService, IGameStateService gameStateService)
{
    #region Events

    // the notes in the corner listen for this
    public event EventHandler<InfluenceChange>? Changed;

    #endregion

    #region Methods

    public RelationshipEntry? Entry(Guid? actor) => actor is { } guid ? gameDataService.Relationships.For(guid) : null;

    /// <summary>The actor's influence now, or null when they have none.</summary>
    public int? Get(Guid? actor)
    {
        if (Entry(actor) is not { } entry) return null;
        if (gameStateService.Influence.TryGetValue(entry.Actor, out var value)) return value;

        var start = entry.Clamp(entry.Start);
        gameStateService.Influence[entry.Actor] = start;
        return start;
    }

    public void Change(Guid? actor, int amount, bool showNote)
    {
        if (amount == 0 || Get(actor) is not { } before || Entry(actor) is not { } entry) return;

        var after = Put(entry, before + amount);
        if (after != before) Changed?.Invoke(this, new InfluenceChange(entry.Actor, after - before, showNote && gameDataService.Relationships.ShowNotes));
    }

    public void Set(Guid? actor, InfluenceSetMode mode, int value)
    {
        if (Get(actor) is not { } before || Entry(actor) is not { } entry) return;

        var target = mode switch
        {
            InfluenceSetMode.AtLeast => Math.Max(before, value),
            InfluenceSetMode.AtMost => Math.Min(before, value),
            _ => value
        };
        Put(entry, target);
    }

    /// <summary>The actor's tier now, counting from 1 at the bottom, or 0 when they have no influence or no tiers.</summary>
    public int Tier(Guid? actor) => Get(actor) is { } value && Entry(actor) is { } entry
        ? RelationshipEntry.TierIndex(Tiers(entry), value)
        : 0;

    /// <summary>The name of the actor's tier now, in the tier set in use, or null when they have none.</summary>
    public string? TierName(Guid? actor) => Get(actor) is { } value && Entry(actor) is { } entry
        ? RelationshipEntry.TierName(Tiers(entry), value) is { Length: > 0 } name ? name : null
        : null;

    #endregion

    #region Private Methods

    // the value kept in range, and the bridge burned when it reaches the burn point
    private int Put(RelationshipEntry entry, int value)
    {
        value = entry.Clamp(value);
        gameStateService.Influence[entry.Actor] = value;
        if (entry is { Burns: true, BurnSwitch.Length: > 0 } && value <= entry.BurnAt) gameStateService.Switches[entry.BurnSwitch] = true;
        return value;
    }

    private IReadOnlyList<RelationshipTier> Tiers(RelationshipEntry entry) =>
        entry.TiersFor(name => gameStateService.Switches.GetValueOrDefault(name));

    #endregion
}
