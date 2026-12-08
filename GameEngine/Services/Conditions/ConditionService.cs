using GameEngine.Services.GameState;
using GameEngine.Models;
using GameEngine.Services.Influence;
using GameEngine.Services.Party;
using GameEngine.Services.Talk;
using GameEngine.Services.Time;
using GameLibrary.Models.Conditions;
using GameLibrary.Utilities;

namespace GameEngine.Services.Conditions;

/// <summary>
/// Checks a page condition against the game state. Self switches are checked against the entity the page belongs to.
/// </summary>
public class ConditionService(
    IGameStateService gameStateService,
    PartyService partyService,
    InfluenceService influenceService,
    LocationTagService locationTagService,
    TimeOfDayService timeOfDayService) : IConditionService
{
    #region Methods

    public bool Passed(Condition condition, MapEntity entity) => condition switch
    {
        SelfSwitchCondition selfSwitch => selfSwitch.SelfSwitch is { } key && selfSwitch.Value == gameStateService.SelfSwitch(entity, key),

        // a switch that was never set is off and a variable that was never set is empty, the same as If reads them
        SwitchCondition @switch => @switch.SwitchName is { } name && gameStateService.Switches.GetValueOrDefault(name) == @switch.Value,
        VariableCondition variable => variable.VariableName is { } name
                                      && ValueComparison.Compare(gameStateService.Variables.GetValueOrDefault(name, string.Empty), variable.Comparison, variable.Value),

        // a conversation played to its end
        SeenCondition seen => seen.Key is { Length: > 0 } key && gameStateService.SeenConversations.Contains(key.Trim()) == seen.Seen,

        // an actor without influence never passes
        InfluenceCondition influence => influenceService.Get(influence.ActorId) is { } value
                                        && ValueComparison.Compare(value.ToString(), influence.Comparison, influence.Value.ToString()),
        TierCondition tier => influenceService.Tier(tier.ActorId) is > 0 and var current
                              && ValueComparison.Compare(current.ToString(), tier.Comparison, tier.Tier.ToString()),

        // a location tag on where the player is
        LocationCondition location => location.Tag is { Length: > 0 } tag && locationTagService.IsOn(tag) == location.Is,

        // the time of day the clock is in, always Day with day and night off
        TimeCondition time => (timeOfDayService.Phase == time.Phase) == time.Is,

        ItemCondition item => Owns(gameStateService.Items.Keys.ToHashSet(), item.OwnItem, item.DoNotOwnItem),
        ActorCondition actor => Owns(gameStateService.OwnedParty, actor.OwnActor, actor.DoNotOwnActor),

        // the party leader's level
        LevelCondition level => partyService.Leader is not { } leader || leader.Level >= level.Level,

        _ => false
    };

    #endregion

    #region Private Methods

    private static bool Owns(HashSet<Guid> owned, Guid? own, Guid? doNotOwn)
    {
        var result = true;
        if (own is { } ownGuid) result = owned.Contains(ownGuid);
        if (doNotOwn is { } doNotOwnGuid) result = !owned.Contains(doNotOwnGuid);
        return result;
    }

    #endregion
}
