using GameEngine.Services.GameState;
using GameEngine.Services.Influence;
using GameEngine.Services.Party;
using GameEngine.Services.Talk;
using GameLibrary.Enumerations;
using GameLibrary.Models.Actions;
using GameLibrary.Models.Modules;
using GameLibrary.Utilities;

namespace GameEngine.Pages.Handlers;

/// <summary>
/// If: runs the branch's actions when its condition passes, the else actions when it doesn't (if it has an
/// else). They run as a list of their own and the page carries on after the branch.
/// </summary>
public class BranchHandler(
    IGameStateService gameStateService,
    PartyService partyService,
    InfluenceService influenceService,
    LocationTagService locationTagService) : ActionHandler<BranchAction>
{
    protected override ActionResult Start(PageRun run, BranchAction action)
    {
        var actions = Passed(run, action) ? action.BranchActions : action.ElseBranch ? action.ElseActions : null;
        if (actions is { Count: > 0 }) run.Lists.Push(new ActionList(actions));
        return ActionResult.Done;
    }

    // a switch, variable or self switch that was never set is off or empty. Actor conditions check the actor as it
    // is in this game. Conditions the engine doesn't keep yet (timers, enemies) take the else branch
    private bool Passed(PageRun run, BranchAction action) => action.ConditionType switch
    {
        BranchConditionType.Switch => action.SwitchConditionName is { } name
                                      && gameStateService.Switches.GetValueOrDefault(name) == action.SwitchConditionValue,
        BranchConditionType.Variable => action.VariableConditionName is { } name
                                        && ValueComparison.Compare(gameStateService.Variables.GetValueOrDefault(name, string.Empty),
                                            action.VariableConditionComparison ?? Comparison.Equals, action.VariableConditionValue),
        BranchConditionType.ConversationSeen => action.SeenConditionKey is { Length: > 0 } key
                                                && gameStateService.SeenConversations.Contains(key.Trim()) == action.SeenConditionValue,
        BranchConditionType.Influence => influenceService.Get(action.InfluenceConditionActor) is { } influence
                                         && Compare(influence, action.InfluenceConditionComparison ?? Comparison.GreaterThanOrEquals, action.InfluenceConditionValue ?? 0),
        BranchConditionType.InfluenceTier => influenceService.Tier(action.InfluenceConditionActor) is > 0 and var tier
                                             && Compare(tier, action.InfluenceConditionComparison ?? Comparison.GreaterThanOrEquals, action.InfluenceConditionValue ?? 1),
        BranchConditionType.Location => !string.IsNullOrWhiteSpace(action.LocationConditionTag)
                                        && locationTagService.IsOn(action.LocationConditionTag) == action.LocationConditionValue,
        BranchConditionType.SelfSwitch => action.SelfSwitchConditionKey is { } key && gameStateService.Find(run, action.SelfSwitchConditionEntity) is { } entity
                                          && gameStateService.SelfSwitch(entity, key) == action.SelfSwitchConditionValue,
        BranchConditionType.ActorInParty => action.ActorInPartyConditionActor is { } actor
                                            && gameStateService.ActiveParty.Contains(actor) == action.ActorInPartyConditionValue,
        BranchConditionType.ActorHasName => partyService.Actor(action.ActorHasNameConditionActor) is { } actor
                                            && string.Equals(actor.Name, action.ActorHasNameConditionName, StringComparison.OrdinalIgnoreCase) == action.ActorHasNameConditionValue,
        BranchConditionType.ActorIsDiscipline => partyService.Actor(action.ActorIsDisciplineConditionActor) is { } actor
                                                 && (actor.DisciplineGuid == action.ActorIsDisciplineConditionDiscipline) == action.ActorIsDisciplineConditionValue,
        BranchConditionType.ActorHasArte => partyService.Actor(action.ActorHasArteConditionActor) is { } actor && action.ActorHasArteConditionArte is { } arte
                                            && actor.Artes.Contains(arte) == action.ActorHasArteConditionValue,
        BranchConditionType.ActorEquipment => partyService.Actor(action.ActorEquipmentConditionActor) is { } actor && action.ActorEquipmentConditionEquipment is { } equipment
                                              && actor.Equipment.Values.Any(x => x.Id == equipment) == action.ActorEquipmentConditionValue,
        BranchConditionType.ActorHasState => partyService.Actor(action.ActorHasStateConditionActor) is { } actor && action.ActorHasStateConditionState is { } state
                                             && actor.States.Contains(state) == action.ActorHasStateConditionValue,
        BranchConditionType.EntityDirection => (action.EntityDirectionConditionPlayer ? gameStateService.Player : gameStateService.Find(run, action.EntityDirectionConditionEntity))?.GetModule<PositionModule>() is { } position
                                               && position.Direction == action.EntityDirectionConditionDirection,

        BranchConditionType.PartyHasItem => action.PartyHasItemConditionItem is { } item
                                            && Compare(gameStateService.Items.GetValueOrDefault(item), action.PartyHasItemConditionComparison, action.PartyHasItemConditionValue ?? 1),
        BranchConditionType.PartyHasMoney => Compare(gameStateService.Money, action.PartyHasMoneyConditionComparison, action.PartyHasMoneyConditionValue ?? 0),
        _ => false
    };

    private static bool Compare(int value, Comparison? comparison, int target) => comparison switch
    {
        Comparison.GreaterThan => value > target,
        Comparison.GreaterThanOrEquals => value >= target,
        Comparison.LessThan => value < target,
        Comparison.LessThanOrEquals => value <= target,
        Comparison.NotEquals => value != target,
        _ => value == target
    };
}
