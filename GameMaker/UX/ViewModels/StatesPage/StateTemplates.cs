using GameLibrary.Enumerations;
using GameLibrary.Models.States;
using GameMaker.UX.Resources;

namespace GameMaker.UX.ViewModels.StatesPage;

/// <summary>
/// A starting point for a state: a common kind (Poison, Shield, Stun ...) with its duration and effects set. The name
/// and icon are left as they are. <see cref="Opens"/> are effects it shows with nothing set yet (the attributes or the
/// tick arte still need picking).
/// </summary>
public sealed record StateTemplate(string Name, string Description, string Glyph, Action<State> Apply, string[] Opens);

public static class StateTemplates
{
    public static IReadOnlyList<StateTemplate> All { get; } =
    [
        new("Poison", "Hurts the holder every second. Pick the tick arte that does the damage.", EngineIcons.Poison, x =>
        {
            Bad(x, seconds: 10);
        }, [StateFields.OverTime]),

        new("Regeneration", "Heals the holder every second. Pick the tick arte that does the healing.", EngineIcons.Heal, x =>
        {
            Good(x, seconds: 10);
        }, [StateFields.OverTime]),

        new("Stun", "The holder can't do anything for a moment.", EngineIcons.Stun, x =>
        {
            Bad(x, seconds: 2);
            x.StunLock = true;
        }, []),

        new("Sleep", "The holder can't do anything until it's hit.", EngineIcons.Sleep, x =>
        {
            Bad(x, seconds: 8);
            x.StunLock = true;
            x.EndsOnDamage = true;
        }, []),

        new("Slow", "The holder walks at 60% speed.", EngineIcons.Slow, x =>
        {
            Bad(x, seconds: 5);
            x.MoveSpeed = 60;
        }, []),

        new("Silence", "The holder can't use artes.", EngineIcons.Silence, x =>
        {
            Bad(x, seconds: 4);
            x.Silence = true;
        }, []),

        new("Shield", "The holder takes half damage.", "", x =>
        {
            Good(x, seconds: 8);
            x.DamageTaken = 50;
        }, []),

        new("Buff", "Raises attributes for a while. Pick which ones.", EngineIcons.Buff, x =>
        {
            Good(x, seconds: 15);
        }, [StateFields.Attributes]),

        new("Debuff", "Lowers attributes for a while. Pick which ones.", EngineIcons.Debuff, x =>
        {
            Bad(x, seconds: 15);
        }, [StateFields.Attributes]),

        new("Taunt", "Enemies holding it go after whoever applied it.", EngineIcons.Taunt, x =>
        {
            Bad(x, seconds: 4);
            x.Taunt = true;
            x.EndsWhenSourceFalls = true;
        }, []),

        new("Charm", "The holder fights for whoever applied it.", EngineIcons.Charm, x =>
        {
            Bad(x, seconds: 6);
            x.Team = StateTeam.Source;
            x.EndsWhenSourceFalls = true;
        }, []),

        new("Blank", "Nothing at all: build it from scratch.", "", x => Bad(x, seconds: 0), [])
    ];

    /// <summary>
    /// Puts the State group back to a new state's, ready for a template. The effects are turned off by the page.
    /// </summary>
    public static void ClearBasics(State state)
    {
        var fresh = new State();
        state.Friendly = fresh.Friendly;
        state.Ticks = fresh.Ticks;
        state.TickInterval = fresh.TickInterval;
        state.RemainsAfterBattle = fresh.RemainsAfterBattle;
        state.EndsWhenSourceFalls = fresh.EndsWhenSourceFalls;
        state.Hidden = fresh.Hidden;
    }

    // at the new state's tick interval of 60, ticks are seconds
    private static void Bad(State state, int seconds) => state.Ticks = seconds;

    private static void Good(State state, int seconds)
    {
        state.Friendly = true;
        state.Ticks = seconds;
    }
}
