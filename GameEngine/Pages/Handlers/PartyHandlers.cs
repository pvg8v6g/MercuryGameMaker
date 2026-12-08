using GameEngine.Scenes;
using GameEngine.Services.GameState;
using GameEngine.Services.Party;
using GameLibrary.Models.Actions;

namespace GameEngine.Pages.Handlers;

/// <summary>
/// Change Money: adds the amount (a negative amount takes it away), the party never has less than nothing.
/// </summary>
public class MoneyHandler(IGameStateService gameStateService) : ActionHandler<MoneyAction>
{
    protected override ActionResult Start(PageRun run, MoneyAction action)
    {
        gameStateService.Money = Math.Max(0, gameStateService.Money + action.MoneyValue);
        return ActionResult.Done;
    }
}

/// <summary>
/// Change Items: adds the amount of the item (a negative amount takes them away). With Show Popup an item given pops up
/// out of the page's entity (a chest), side by side with any others it gives at the same moment, and with wait for
/// completion the page holds until it has gone.
/// </summary>
public class ChangeItemHandler(PartyService partyService, IGameStateService gameStateService, ItemPopups itemPopups) : ActionHandler<ChangeItemAction>
{
    protected override ActionResult Start(PageRun run, ChangeItemAction action)
    {
        if (action.ItemId is not { } item) return ActionResult.Done;

        partyService.ChangeItem(item, action.Amount);

        // what {received} in dialogue shows: everything this page has given, the same item twice adds up
        if (action.Amount > 0)
        {
            var received = gameStateService.ReceivedItems;
            if (gameStateService.ReceivedBy != run)
            {
                received.Clear();
                gameStateService.ReceivedBy = run;
            }

            var index = received.FindIndex(x => x.Item == item);
            if (index >= 0) received[index] = (item, received[index].Amount + action.Amount);
            else received.Add((item, action.Amount));
        }

        if (!action.ShowPopup || action.Amount <= 0 || itemPopups.Show(run.Entity, item) is not { } popup) return ActionResult.Done;

        if (!action.WaitForCompletion) return ActionResult.Done;
        run.State<PopupState>().Popup = popup;
        return ActionResult.Busy;
    }

    protected override ActionResult Update(PageRun run, ChangeItemAction action)
    {
        return run.State<PopupState>().Popup is { } popup && itemPopups.IsPlaying(popup) ? ActionResult.Busy : ActionResult.Done;
    }

    private class PopupState
    {
        public ItemPopups.Popup? Popup { get; set; }
    }
}

/// <summary>
/// Change Party: adds the actor to the end of the party (initialize: as it was made in the editor) or takes it out.
/// The first in the party is the leader the player walks around as.
/// </summary>
public class PartyHandler(PartyService partyService) : ActionHandler<PartyAction>
{
    protected override ActionResult Start(PageRun run, PartyAction action)
    {
        if (action.ActorId is not { } actor) return ActionResult.Done;

        if (action.Add) partyService.AddToParty(actor, action.Initialize);
        else partyService.RemoveFromParty(actor);
        return ActionResult.Done;
    }
}

/// <summary>
/// Recover All: full life, mana and shield for the actor (or the whole party when none is picked), and its states
/// cleared when asked.
/// </summary>
public class RecoverHandler(PartyService partyService) : ActionHandler<RecoverAction>
{
    protected override ActionResult Start(PageRun run, RecoverAction action)
    {
        foreach (var actor in partyService.Targets(action.ActorId))
        {
            actor.Life = actor.MaxLife;
            actor.Mana = actor.MaxMana;
            actor.Shield = actor.MaxShield;
            if (action.ClearStates) actor.States.Clear();
        }

        return ActionResult.Done;
    }
}
