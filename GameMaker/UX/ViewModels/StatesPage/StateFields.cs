using GameLibrary.Enumerations;
using GameLibrary.Models.States;
using GameLibrary.Services.GameData;
using GameMaker.UX.ViewModels.Fields;
using GameMaker.UX.ViewModels.Rows;
using GameMaker.UX.Resources;

namespace GameMaker.UX.ViewModels.StatesPage;

/// <summary>
/// What the States page edits, described once: the fixed State group and the effects a state can be built from. The
/// keys are what templates open (<see cref="StateTemplates"/>).
/// </summary>
public static class StateFields
{
    #region Keys

    public const string Stacks = "stacks";
    public const string Attributes = "attributes";
    public const string Elements = "elements";
    public const string OverTime = "overTime";
    public const string Stun = "stun";
    public const string BlockActions = "blockActions";
    public const string MoveSpeed = "moveSpeed";
    public const string CastSpeed = "castSpeed";
    public const string DamageTaken = "damageTaken";
    public const string LifeSteal = "lifeSteal";
    public const string Reflect = "reflect";
    public const string Bodyguard = "bodyguard";
    public const string CantFall = "cantFall";
    public const string Unstoppable = "unstoppable";
    public const string Taunt = "taunt";
    public const string Cloak = "cloak";
    public const string Fear = "fear";
    public const string ChangeSides = "changeSides";
    public const string HealThreat = "healThreat";
    public const string BreaksEarly = "breaksEarly";
    public const string KeepsStatesOff = "keepsStatesOff";

    #endregion

    #region Option names

    private static readonly (StateTeam, string, string?)[] Teams =
    [
        (StateTeam.None, "Its own side", "It stays on its side; only the AI takes it over."),
        (StateTeam.Source, "Whoever applied it", "The holder fights for the side of whoever applied it (Charmed)."),
        (StateTeam.Neutral, "Nobody", "The holder fights everyone (Confused).")
    ];

    #endregion

    #region Builders

    /// <summary>
    /// The State group and every effect, in the order the page shows them.
    /// </summary>
    public static FieldGroups<State> Effects(IGameDataService data)
    {
        var state = new FieldGroup<State>("state", "State", "Whether it's good or bad, and how long it lasts.", EngineIcons.States)
            .Toggle("Good State", "A buff, ward or regeneration. Artes and items that remove bad states leave good ones alone. Off means it's an ailment or debuff.",
                x => x.Friendly, (x, v) => x.Friendly = v)
            .Number("Lasts (seconds)", "How long it lasts. 0 lasts until something removes it.", Duration, SetDuration, min: 0)
            .Toggle("Stays After Battle", "Every state is removed when a battle ends unless it stays.", x => x.RemainsAfterBattle, (x, v) => x.RemainsAfterBattle = v)
            .Toggle("Ends When Its Source Falls", "For taunts, fears and links: it ends when whoever applied it falls. Poisons and burns keep going.",
                x => x.EndsWhenSourceFalls, (x, v) => x.EndsWhenSourceFalls = v)
            .Toggle("Hidden From the HUD", "It never shows on the battle HUD.", x => x.Hidden, (x, v) => x.Hidden = v);

        var stacks = new FieldGroup<State>(Stacks, "Stacks", "More than one can be on a fighter at once. Every stack adds its changes again, and they share one timer.", EngineIcons.Stacks)
            .Whole("Max Stacks", null, x => x.MaxStacks, (x, v) => x.MaxStacks = v, min: 2)
            .Effect(used: x => x.Stackable, add: x =>
            {
                x.Stackable = true;
                x.MaxStacks = 3;
            }, reset: x =>
            {
                x.Stackable = false;
                x.MaxStacks = 1;
            });

        var attributes = new FieldGroup<State>(Attributes, "Attribute Changes", "Raises or lowers attributes while it lasts: a buff or a debuff.", "")
            .Amounts("Attributes", null, new RecordRows<State, AmountRow<State>>(data.Attributes, x => new AmountRow<State>(x, s => s.AttributeChanges, 0, s => s.AttributePercents)),
                "A flat change (-20 is 20 less), then a percent change (-20 is 20% less), for each stack.", hasPercent: true)
            .Effect(used: x => x.AttributeChanges.Count > 0 || x.AttributePercents.Count > 0, add: _ => { }, reset: x =>
            {
                x.AttributeChanges.Clear();
                x.AttributePercents.Clear();
            });

        var elements = new FieldGroup<State>(Elements, "Element Rates", "Makes the holder weaker or stronger against elements.", EngineIcons.Element)
            .Amounts("Elements", null, new RecordRows<State, AmountRow<State>>(data.Elements, x => new AmountRow<State>(x, s => s.ElementChanges, 100, unit: "%")),
                "The rate it sets, added to the fighter's others the way equipment's are: 100 is no change, 50 takes 50 points off, 150 adds 50.")
            .Effect(used: x => x.ElementChanges.Count > 0, add: _ => { }, reset: x => x.ElementChanges.Clear());

        var overTime = new FieldGroup<State>(OverTime, "Over Time", "Does something to the holder every so often: a poison, a burn, a regeneration.", "")
            .Picker("Tick Arte", "Lands on the holder every tick, and only on the holder: the arte's targets and hitboxes don't matter. Its damage or healing uses the numbers of whoever applied the state. It costs nothing.",
                data.Artes, x => x.TickArte, (x, v) => x.TickArte = v, showIcons: true)
            .Picker("Tick Animation", "Plays on the holder every tick.", data.Animations, x => x.TickAnimation == Guid.Empty ? null : x.TickAnimation,
                (x, v) => x.TickAnimation = v ?? Guid.Empty)
            .Number("Tick Every (seconds)", "How often it ticks. The duration stays the same when this changes.", x => Math.Round(x.TickInterval / 60.0, 2), SetTickInterval, min: 0.02)
            .Effect(used: x => x.TickArte is not null || x.TickAnimation != Guid.Empty, add: _ => { }, reset: x =>
            {
                x.TickArte = null;
                x.TickAnimation = Guid.Empty;
            });

        var stun = new FieldGroup<State>(Stun, "Stun", "The holder can do nothing: no walking, turning or artes, and a cast is broken.", EngineIcons.Stun)
            .Toggle("Can Still Use Artes", "It can still use artes where it stands (a root or a snare), but can't walk or turn.", x => x.CanUseArtes, (x, v) => x.CanUseArtes = v)
            .Effect(used: x => x.StunLock, add: x => x.StunLock = true, reset: x =>
            {
                x.StunLock = false;
                x.CanUseArtes = false;
            });

        var blockActions = new FieldGroup<State>(BlockActions, "Block Actions", "Stops the holder using artes or items. It can still walk and turn. Bosses aren't immune.", EngineIcons.BlockActions)
            .Toggle("Silence", "No artes at all, and a cast is broken.", x => x.Silence, (x, v) => x.Silence = v)
            .Toggle("Seal", "No artes that have a cast time. Instant ones still work.", x => x.Seal, (x, v) => x.Seal = v)
            .Toggle("No Items", null, x => x.NoItems, (x, v) => x.NoItems = v)
            .Effect(used: x => x.Silence || x.Seal || x.NoItems, add: x => x.Silence = true, reset: x =>
            {
                x.Silence = false;
                x.Seal = false;
                x.NoItems = false;
            });

        var moveSpeed = Percent(MoveSpeed, "Move Speed", "How fast the holder walks: 100 is normal, 60 is a slow. Several states multiply.", "",
            "Speed (%)", x => x.MoveSpeed, (x, v) => x.MoveSpeed = v, none: 100, start: 60);

        var castSpeed = Percent(CastSpeed, "Cast Time", "How long the holder's casts take: 50 is twice as fast, 0 makes them instant. Several states multiply.", "\uE916",
            "Cast Time (%)", x => x.CastSpeed, (x, v) => x.CastSpeed = v, none: 100, start: 50);

        var damageTaken = Percent(DamageTaken, "Damage Taken", "How much of all damage the holder takes: 50 is half (a shield), 0 is none (Invincible), 125 is a quarter more (Marked).",
            "", "Damage Taken (%)", x => x.DamageTaken, (x, v) => x.DamageTaken = v, none: 100, start: 50);

        var lifeSteal = Percent(LifeSteal, "Life Steal", "The holder heals by a share of the Life damage its artes deal.", EngineIcons.Drain,
            "Life Steal (%)", x => x.LifeSteal, (x, v) => x.LifeSteal = v, none: 0, start: 20);

        var reflect = Percent(Reflect, "Reflect", "A share of the damage the holder takes is dealt straight back to whoever hit it.", EngineIcons.Reflect,
            "Reflect (%)", x => x.Reflect, (x, v) => x.Reflect = v, none: 0, start: 30);

        var bodyguard = Percent(Bodyguard, "Bodyguard", "A share of the damage the holder takes goes to whoever applied the state instead. Nothing moves once they've fallen.", EngineIcons.Bodyguard,
            "Redirected (%)", x => x.Redirect, (x, v) => x.Redirect = v, none: 0, start: 50);

        var healThreat = Percent(HealThreat, "Healing Threat", "How much of the usual Threat the holder's healing builds: 0 is none.", "",
            "Threat (%)", x => x.HealThreat, (x, v) => x.HealThreat = v, none: 100, start: 50);

        var cantFall = Flag(CantFall, "Can't Fall", "A hit that would take the holder's last Life leaves it on 1 instead (Undying).", "", x => x.CantFall, (x, v) => x.CantFall = v);

        var unstoppable = Flag(Unstoppable, "Unstoppable", "The holder can't be knocked back or moved by anyone else's arte. Keep stuns off with Keeps States Off.", EngineIcons.Unstoppable,
            x => x.Unstoppable, (x, v) => x.Unstoppable = v);

        var taunt = Flag(Taunt, "Taunt", "An enemy holding it goes after whoever applied it. A party member holding it does far less damage to anyone else.", EngineIcons.Taunt,
            x => x.Taunt, (x, v) => x.Taunt = v);

        var cloak = Flag(Cloak, "Can't Be Targeted", "A cloak: the AI can't pick the holder as a target or aim at it. An area can still catch it.", EngineIcons.CantBeTargeted,
            x => x.CantBeTargeted, (x, v) => x.CantBeTargeted = v);

        var fear = Flag(Fear, "Fear", "The holder runs from whoever applied it and can't use artes. The AI drives it, even the leader.", EngineIcons.Fear,
            x => x.Fear, (x, v) => x.Fear = v);

        var changeSides = new FieldGroup<State>(ChangeSides, "Change Sides", "The holder fights for someone else while it lasts: a charm or a confusion.", EngineIcons.Charm)
            .Choice("Fights For", "Everyone else still treats the holder by its own side.", x => x.Team, (x, v) => x.Team = v, Teams)
            .Toggle("The AI Takes Control", "The AI drives the holder, even the leader. Changing sides or a fear does this anyway.", x => x.AiControl, (x, v) => x.AiControl = v)
            .Effect(used: x => x.Team != StateTeam.None || x.AiControl, add: x => x.Team = StateTeam.Source, reset: x =>
            {
                x.Team = StateTeam.None;
                x.AiControl = false;
            });

        var breaksEarly = new FieldGroup<State>(BreaksEarly, "Breaks Early", "It ends before its time when the holder is hit or acts.", EngineIcons.BreaksEarly)
            .Toggle("When Hit", "It ends the moment the holder takes damage (Asleep).", x => x.EndsOnDamage, (x, v) => x.EndsOnDamage = v)
            .Toggle("When Acting", "It ends the moment the holder uses an arte (Hidden).", x => x.EndsOnAction, (x, v) => x.EndsOnAction = v)
            .Effect(used: x => x.EndsOnDamage || x.EndsOnAction, add: x => x.EndsOnDamage = true, reset: x =>
            {
                x.EndsOnDamage = false;
                x.EndsOnAction = false;
            });

        var keepsStatesOff = new FieldGroup<State>(KeepsStatesOff, "Keeps States Off", "Other states can't be put on the holder while it has this one (a ward).", EngineIcons.KeepStatesOff)
            .Toggles("States", null, new RecordRows<State, ToggleRow<State>>(data.States, x => new ToggleRow<State>(x, s => s.ResistStates), leaveOutTarget: true))
            .Effect(used: x => x.ResistStates.Count > 0, add: _ => { }, reset: x => x.ResistStates.Clear());

        return new FieldGroups<State>(state, attributes, elements, overTime, damageTaken, stun, blockActions, moveSpeed, castSpeed, stacks, lifeSteal, reflect,
            bodyguard, cantFall, unstoppable, taunt, cloak, fear, changeSides, healThreat, breaksEarly, keepsStatesOff);
    }

    #endregion

    #region Duration

    // the duration is kept as ticks of the tick interval; the page shows it in seconds
    public static double Duration(State state) => Math.Round(state.Ticks * state.TickInterval / 60.0, 2);

    private static void SetDuration(State state, double seconds) => state.Ticks = (int) Math.Round(seconds * 60 / Math.Max(1, state.TickInterval));

    // a new tick interval keeps the duration in seconds as close as the new ticks allow
    private static void SetTickInterval(State state, double seconds)
    {
        var lasts = state.Ticks * state.TickInterval;
        state.TickInterval = Math.Max(1, (int) Math.Round(seconds * 60));
        state.Ticks = (int) Math.Round(lasts / (double) state.TickInterval);
    }

    #endregion

    #region Helpers

    // an effect that's one percent, there while it isn't its no-change number
    private static FieldGroup<State> Percent(string key, string title, string description, string glyph, string label, Func<State, int> get, Action<State, int> set, int none, int start)
    {
        return new FieldGroup<State>(key, title, description, glyph)
            .Whole(label, null, get, set, min: 0)
            .Effect(used: x => get(x) != none, add: x => set(x, start), reset: x => set(x, none));
    }

    // an effect with nothing to set: on while it's there
    private static FieldGroup<State> Flag(string key, string title, string description, string glyph, Func<State, bool> get, Action<State, bool> set)
    {
        return new FieldGroup<State>(key, title, description, glyph)
            .Effect(used: get, add: x => set(x, true), reset: x => set(x, false));
    }

    #endregion
}
