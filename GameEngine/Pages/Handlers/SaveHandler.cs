using GameEngine.Interface;
using GameEngine.Services.GameState;
using GameEngine.Services.Party;
using GameEngine.Systems;
using GameLibrary.Models.Actions;

namespace GameEngine.Pages.Handlers;

/// <summary>
/// Save Game: a save point. Recovers the party (when set), so the save holds them recovered, plays its animation on
/// the player (when it has one) and lets it finish, then opens the save slots. The page waits until the player has
/// saved or backed out.
/// </summary>
public class SaveHandler(
    IGameStateService gameStateService,
    PartyService partyService,
    AnimationSystem animationSystem,
    SaveSlotScreen slots) : ActionHandler<SaveAction>
{
    protected override ActionResult Start(PageRun run, SaveAction action)
    {
        if (action.RecoverParty)
        {
            foreach (var actor in partyService.Targets(null))
            {
                actor.Life = actor.MaxLife;
                actor.Mana = actor.MaxMana;
                actor.Shield = actor.MaxShield;
            }
        }

        var state = run.State<SaveState>();
        state.SlotsOpen = false;
        if (action.AnimationId is { } animation && gameStateService.Player is { } player) animationSystem.Play(player, animation);
        return Update(run, action);
    }

    // the animation plays out first (the slots pause the map, which would freeze it), then the slots open
    protected override ActionResult Update(PageRun run, SaveAction action)
    {
        var state = run.State<SaveState>();
        if (!state.SlotsOpen)
        {
            if (gameStateService.Player is { } player && animationSystem.IsPlaying(player)) return ActionResult.Busy;

            state.SlotsOpen = true;
            slots.Open(SaveSlotMode.Save);
            return ActionResult.Busy;
        }

        if (slots.IsActive) return ActionResult.Busy;

        slots.TakeResult();
        return ActionResult.Done;
    }

    private class SaveState
    {
        public bool SlotsOpen { get; set; }
    }
}
