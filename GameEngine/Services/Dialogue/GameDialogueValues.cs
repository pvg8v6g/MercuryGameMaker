using GameEngine.Services.GameState;
using GameEngine.Services.Influence;
using GameEngine.Services.Party;
using GameLibrary.Dialogue;
using GameLibrary.Models.Fighter;
using GameLibrary.Services.GameData;

namespace GameEngine.Services.Dialogue;

/// <summary>
/// Answers dialogue's value tags and speakers from the game as it is now: variables, switches, the party, what it
/// carries and its money. Read on the game loop thread.
/// </summary>
public class GameDialogueValues(
    IGameDataService gameDataService,
    IGameStateService gameStateService,
    PartyService partyService,
    InfluenceService influenceService)
    : DialogueValuesBase(gameDataService)
{
    protected override string Variable(string name) => gameStateService.Variables.GetValueOrDefault(name, string.Empty);

    protected override bool Switch(string name) => gameStateService.Switches.GetValueOrDefault(name);

    protected override int Money => gameStateService.Money;

    protected override int Count(Guid item) => gameStateService.Items.GetValueOrDefault(item);

    protected override IReadOnlyList<Guid> Party => gameStateService.ActiveParty;

    protected override string? MapName => gameStateService.ActiveMap?.Name;

    protected override Fighter Current(Fighter actor) => partyService.Actor(actor.Guid) ?? actor;

    protected override DialogueValue? Influence(string? name) =>
        Database(name) is { } actor && influenceService.Get(actor.Guid) is { } value ? new DialogueValue(value.ToString()) : null;

    protected override IReadOnlyList<(Guid Item, int Amount)> Received => gameStateService.ReceivedItems;

    protected override DialogueValue? Tier(string? name) =>
        Database(name) is { } actor && influenceService.TierName(actor.Guid) is { } tier ? new DialogueValue(tier) : null;
}
