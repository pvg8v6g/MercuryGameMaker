using GameLibrary.Enumerations;
using GameLibrary.Models.Artes;
using GameLibrary.Services.GameData;
using GameMaker.UX.ViewModels.Fields;
using GameMaker.UX.ViewModels.Rows;
using GameMaker.UX.Resources;

namespace GameMaker.UX.ViewModels.ArtesPage;

/// <summary>
/// What the Artes page edits, described once: the fixed Casting group, the effects an arte can be built from, and
/// the AI group. The page is built from these; a new arte setting only needs a line here to show up in the editor.
/// The keys are what templates open (<see cref="ArteTemplates"/>).
/// </summary>
public static class ArteFields
{
    #region Keys

    public const string Damage = "damage";
    public const string MultiHit = "multiHit";
    public const string Drain = "drain";
    public const string AddStates = "addStates";
    public const string RemoveStates = "removeStates";
    public const string UserStates = "userStates";
    public const string KnockBack = "knockBack";
    public const string MoveUser = "moveUser";
    public const string Bonus = "bonus";
    public const string MissingLife = "missingLife";
    public const string Lockout = "lockout";
    public const string BreaksCast = "breaksCast";
    public const string LastStand = "lastStand";
    public const string Element = "element";

    #endregion

    #region Option names

    public static readonly (EffectScope, string, string?)[] Scopes =
    [
        (EffectScope.Enemies, "Enemies", "Every enemy inside its hitboxes."),
        (EffectScope.Allies, "Allies", "Every ally inside its hitboxes, the user included."),
        (EffectScope.Self, "Only the user", "Only the fighter using it, wherever its hitboxes are."),
        (EffectScope.Party, "The whole party", "Every member of the user's party wherever they are, standing or downed. No hitboxes needed."),
        (EffectScope.All, "Everyone", "Every fighter inside its hitboxes, on both sides."),
        (EffectScope.AllNotDead, "Everyone standing", "Every fighter inside its hitboxes who is still up."),
        (EffectScope.DeadAlly, "A fallen ally", "Allies who are down, inside its hitboxes (a revive)."),
        (EffectScope.DeadEnemy, "A fallen enemy", "Enemies who are down, inside its hitboxes."),
        (EffectScope.AllDead, "Everyone fallen", "Every downed fighter inside its hitboxes."),
        (EffectScope.Passive, "Nobody (passive)", "It's never cast: a passive arte.")
    ];

    private static readonly (ItemUse, string, string?)[] Uses =
    [
        (ItemUse.BattleOnly, "In battle", null),
        (ItemUse.Anywhere, "In battle and from the menu", null),
        (ItemUse.MenuOnly, "Only from the menu", null),
        (ItemUse.None, "Never", "It can't be used: something else activates it (a projectile, another arte).")
    ];

    private static readonly (ArteMove, string, string?)[] Moves =
    [
        (ArteMove.Forward, "Lunge forward", "Lands first, then dashes up to Tiles the way the user faces, cutting everything it passes."),
        (ArteMove.Back, "Leap back", "Jumps up to Tiles back first, then lands it."),
        (ArteMove.BehindTarget, "Slip behind the target", "Slips behind the nearest opponent within Tiles first."),
        (ArteMove.ToTarget, "Leap to the target", "Leaps next to the nearest opponent within Tiles first."),
        (ArteMove.ToAlly, "Leap to a hurt ally", "Leaps next to the most hurt ally within Tiles first.")
    ];

    private static readonly (ArteBonus, string, string?)[] Bonuses =
    [
        (ArteBonus.TargetLowLife, "The target is low on Life", "Targets under Life Below get the bonus."),
        (ArteBonus.UserLowLife, "The user is low on Life", "Every target gets the bonus while the user is under Life Below."),
        (ArteBonus.TargetHasState, "The target has a state", "Targets holding any of the ticked states get the bonus.")
    ];

    private static readonly (MissingLifeScaling, string, string?)[] MissingLives =
    [
        (MissingLifeScaling.User, "The user's", "The lower the user's Life, the harder it hits (or heals)."),
        (MissingLifeScaling.Target, "The target's", "The lower the target's Life, the more it does (a triage heal, an execute).")
    ];

    private static readonly (ArteTiming, string, string?)[] Timings =
    [
        (ArteTiming.AnyTime, "Any time", null),
        (ArteTiming.Opening, "Early in a fight", "While the other side still has most of its Life."),
        (ArteTiming.Late, "Late in a fight", "Once the other side is under half of its Life."),
        (ArteTiming.LowLifeTarget, "To finish someone off", "Only when it would hit someone who's nearly down.")
    ];

    #endregion

    #region Builders

    /// <summary>
    /// The Casting group and every effect, in the order the page shows them.
    /// </summary>
    public static FieldGroups<Arte> Effects(IGameDataService data)
    {
        var casting = new FieldGroup<Arte>("casting", "Casting", "What it costs, how long it takes and who it's for.", "")
            .Choice("Targets", "Who it lands on.", x => x.EffectScope, (x, v) => x.EffectScope = v, Scopes)
            .Whole("Mana Cost", null, x => x.Cost, (x, v) => x.Cost = v, min: 0)
            .Seconds("Cast Time (seconds)", "How long it takes to cast. The caster can't move or cancel while casting.", x => x.CastTime, (x, v) => x.CastTime = v)
            .Seconds("Cooldown (seconds)", "How long before it can be used again. 0 for none.", x => x.Cooldown, (x, v) => x.Cooldown = v)
            .Choice("Can Be Used", null, x => x.ArteUse, (x, v) => x.ArteUse = v, Uses);

        var damage = new FieldGroup<Arte>(Damage, "Damage or Healing", "Hurts or heals the fighters it lands on, scaled by the user's Power.", EngineIcons.Damage)
            .Number("Life (x Power)", "1 is 1x the user's Power, 0.7 is 70%. A negative number heals.", x => x.HpDamage, (x, v) => x.HpDamage = v)
            .Whole("Mana", "Mana it takes away. A negative number gives mana back.", x => x.ManaDamage, (x, v) => x.ManaDamage = v)
            .Whole("Variance (%)", "How much each hit can swing either way: 10 makes 100 land anywhere from 90 to 110.", x => x.Variance, (x, v) => x.Variance = v, min: 0, max: 100)
            .Whole("Crit Bonus (%)", "Added to the user's critical chance for this arte.", x => x.CritBonus, (x, v) => x.CritBonus = v)
            .Toggle("Always Crits", "Every hit is critical.", x => x.AlwaysCrits, (x, v) => x.AlwaysCrits = v)
            .Effect(used: x => x.HpDamage != 0 || x.ManaDamage != 0 || x.Variance != 0 || x.CritBonus != 0 || x.AlwaysCrits,
                add: x =>
                {
                    x.HpDamage = 1;
                    x.Variance = 10;
                },
                reset: x =>
                {
                    x.HpDamage = 0;
                    x.ManaDamage = 0;
                    x.Variance = 0;
                    x.CritBonus = 0;
                    x.AlwaysCrits = false;
                });

        var multiHit = new FieldGroup<Arte>(MultiHit, "Multiple Hits", "Lands more than once on the same spot: a flurry, or healing ground.", EngineIcons.MultipleHits)
            .Whole("Hits", "How many times it lands. Every hit lands where the first one did.", x => x.Hits, (x, v) => x.Hits = v, min: 2)
            .Seconds("Seconds Between Hits", null, x => x.HitInterval, (x, v) => x.HitInterval = v, min: 0.02)
            .Effect(used: x => x.Hits > 1, add: x => x.Hits = 3, reset: x =>
            {
                x.Hits = 1;
                x.HitInterval = 10;
            });

        var drain = new FieldGroup<Arte>(Drain, "Drain", "The user gets Life or mana back from what it lands.", EngineIcons.Drain)
            .Whole("Life Steal (%)", "The percent of the Life damage it deals that heals the user.", x => x.LifeSteal, (x, v) => x.LifeSteal = v, min: 0)
            .Whole("Mana per Target", "Mana the user gets back for every fighter it lands on.", x => x.ManaGain, (x, v) => x.ManaGain = v)
            .Effect(used: x => x.LifeSteal > 0 || x.ManaGain != 0, add: x => x.LifeSteal = 25, reset: x =>
            {
                x.LifeSteal = 0;
                x.ManaGain = 0;
            });

        var addStates = new FieldGroup<Arte>(AddStates, "Add States", "Puts states on the fighters it lands on: poison, stun, a shield.", "")
            .Toggle("Only One, Drawn at Random", "Only one of the ticked states goes on each target, drawn for each one.", x => x.RandomState, (x, v) => x.RandomState = v)
            .Chances("States", "Tick a state to add it. The number is its percent chance of going on.",
                new RecordRows<Arte, ChanceRow<Arte>>(data.States, x => new ChanceRow<Arte>(x, a => a.AddStates, a => a.StateChances)))
            .Effect(used: x => x.AddStates.Count > 0 || x.RandomState, add: _ => { }, reset: x =>
            {
                x.AddStates.Clear();
                x.StateChances.Clear();
                x.RandomState = false;
            });

        var removeStates = new FieldGroup<Arte>(RemoveStates, "Remove States", "Takes states off the fighters it lands on: a cure, or a dispel.", EngineIcons.Heal)
            .Toggle("All Bad States", "Every state that isn't Friendly (poisons, stuns, debuffs). It never gets a fallen fighter up: tick Incapacitated for that.", x => x.RemoveNegativeStates, (x, v) => x.RemoveNegativeStates = v)
            .Toggle("All Good States", "Every Friendly state (buffs, wards): a dispel.", x => x.RemovePositiveStates, (x, v) => x.RemovePositiveStates = v)
            .Toggles("States", null, new RecordRows<Arte, ToggleRow<Arte>>(data.States, x => new ToggleRow<Arte>(x, a => a.RemoveStates)))
            .Effect(used: x => x.RemoveStates.Count > 0 || x.RemoveNegativeStates || x.RemovePositiveStates, add: _ => { }, reset: x =>
            {
                x.RemoveStates.Clear();
                x.RemoveNegativeStates = false;
                x.RemovePositiveStates = false;
            });

        var userStates = new FieldGroup<Arte>(UserStates, "States on the User", "Puts states on the user when it's released, whoever else it lands on: a stance, a self buff.", "")
            .Toggles("States", null, new RecordRows<Arte, ToggleRow<Arte>>(data.States, x => new ToggleRow<Arte>(x, a => a.UserStates)))
            .Effect(used: x => x.UserStates.Count > 0, add: _ => { }, reset: x => x.UserStates.Clear());

        var knockBack = new FieldGroup<Arte>(KnockBack, "Knock Back", "Pushes every fighter it lands on away. Unstoppable fighters stay put.", EngineIcons.KnockBack)
            .Whole("Tiles", null, x => x.KnockBack, (x, v) => x.KnockBack = v, min: 1)
            .Effect(used: x => x.KnockBack > 0, add: x => x.KnockBack = 1, reset: x => x.KnockBack = 0);

        var moveUser = new FieldGroup<Arte>(MoveUser, "Move the User", "Dashes, leaps or blinks the user as part of it. Walls and fighters stop a move short.", "")
            .Choice("How", null, x => x.UserMove, (x, v) => x.UserMove = v, Moves)
            .Whole("Tiles", "How far the user moves, or how far away a target or ally can be for the leaps.", x => x.MoveTiles, (x, v) => x.MoveTiles = v, min: 1)
            .Effect(used: x => x.UserMove != ArteMove.None, add: x => x.UserMove = ArteMove.Forward, reset: x =>
            {
                x.UserMove = ArteMove.None;
                x.MoveTiles = 3;
            });

        var bonus = new FieldGroup<Arte>(Bonus, "Bonus", "Does more to some targets: an execute, or a combo with a state.", "")
            .Choice("Bonus When", null, x => x.BonusCondition, (x, v) => x.BonusCondition = v, Bonuses)
            .Whole("Life Below (%)", null, x => x.BonusLifePercent, (x, v) => x.BonusLifePercent = v, min: 0, max: 100, when: x => x.BonusCondition is ArteBonus.TargetLowLife or ArteBonus.UserLowLife)
            .Number("Bonus Damage (x)", "Times the damage or healing: 2 is double, 1 is no change.", x => x.BonusDamage, (x, v) => x.BonusDamage = v, min: 0)
            .Toggle("Bonus Always Crits", null, x => x.BonusCrits, (x, v) => x.BonusCrits = v)
            .Toggle("Only Lands With the Bonus", "It passes over every target that doesn't get the bonus (an arte that only works on a charmed enemy).", x => x.BonusRequired, (x, v) => x.BonusRequired = v)
            .Toggles("Bonus States", "A target holding any of these gets the bonus.", new RecordRows<Arte, ToggleRow<Arte>>(data.States, x => new ToggleRow<Arte>(x, a => a.BonusStates)),
                when: x => x.BonusCondition == ArteBonus.TargetHasState)
            .Effect(used: x => x.BonusCondition != ArteBonus.None, add: x =>
            {
                x.BonusCondition = ArteBonus.TargetLowLife;
                x.BonusDamage = 2;
            }, reset: x =>
            {
                x.BonusCondition = ArteBonus.None;
                x.BonusLifePercent = 30;
                x.BonusDamage = 1;
                x.BonusCrits = false;
                x.BonusRequired = false;
                x.BonusStates.Clear();
            });

        var missingLife = new FieldGroup<Arte>(MissingLife, "Stronger When Hurt", "Does more the more Life is missing.", "")
            .Choice("Whose Life", null, x => x.MissingLifeScaling, (x, v) => x.MissingLifeScaling = v, MissingLives)
            .Whole("At No Life (+%)", "How much more it does with no Life left, rising evenly from nothing at full Life: 100 is double.", x => x.MissingLifeBonus, (x, v) => x.MissingLifeBonus = v, min: 0)
            .Effect(used: x => x.MissingLifeScaling != MissingLifeScaling.None, add: x => x.MissingLifeScaling = MissingLifeScaling.User, reset: x =>
            {
                x.MissingLifeScaling = MissingLifeScaling.None;
                x.MissingLifeBonus = 100;
            });

        var lockout = new FieldGroup<Arte>(Lockout, "Lock Out Artes", "Puts every arte of the fighters it lands on on cooldown.", "")
            .Seconds("Seconds", "Artes that already have longer to wait keep their own cooldown.", x => x.TargetCooldown, (x, v) => x.TargetCooldown = v, min: 0.02)
            .Effect(used: x => x.TargetCooldown > 0, add: x => x.TargetCooldown = 180, reset: x => x.TargetCooldown = 0);

        var breaksCast = new FieldGroup<Arte>(BreaksCast, "Break Casts", "Interrupts the cast of every fighter it lands on, whatever their Concentration.", EngineIcons.BreakCasts)
            .Effect(used: x => x.BreaksCast, add: x => x.BreaksCast = true, reset: x => x.BreaksCast = false);

        var lastStand = new FieldGroup<Arte>(LastStand, "Last Stand", "Can only be used while the user is low on Life.", EngineIcons.LastStand)
            .Whole("Usable Below Life (%)", null, x => x.UserLifeBelow, (x, v) => x.UserLifeBelow = v, min: 1, max: 100)
            .Effect(used: x => x.UserLifeBelow > 0, add: x => x.UserLifeBelow = 30, reset: x => x.UserLifeBelow = 0);

        var element = new FieldGroup<Arte>(Element, "Element", "Fire, ice, holy ...: what fighters resist or are weak to.", EngineIcons.Element)
            .Toggles("Elements", null, new RecordRows<Arte, ToggleRow<Arte>>(data.Elements, x => new ToggleRow<Arte>(x, a => a.Elements)))
            .Effect(used: x => x.Elements.Count > 0, add: _ => { }, reset: x => x.Elements.Clear());

        return new FieldGroups<Arte>(casting, damage, element, multiHit, addStates, removeStates, userStates, drain, knockBack, moveUser, bonus, missingLife,
            lockout, breaksCast, lastStand);
    }

    /// <summary>
    /// How the AI decides to use it.
    /// </summary>
    public static FieldGroups<Arte> Ai()
    {
        var ai = new FieldGroup<Arte>("ai", "How the AI Uses It", "Allies and enemies the computer controls read these.", "")
            .Choice("When", "When in a fight the AI may use it.", x => x.AiTiming, (x, v) => x.AiTiming = v, Timings)
            .Whole("Targets Wanted", "How many fighters it should catch before the AI uses it. Never more than are still standing.", x => x.TargetsWanted, (x, v) => x.TargetsWanted = v, min: 1)
            .Whole("Threat", "Changes the user's Threat when it's used, on top of what its damage or healing builds. Positive for a tank, negative for a Threat drop.", x => x.Threat, (x, v) => x.Threat = v)
            .Toggle("Risky", "The AI only uses a risky arte when it loses its temper: hurt badly, an ally falling, or just in a mood.", x => x.Risky, (x, v) => x.Risky = v);

        return new FieldGroups<Arte>(ai);
    }

    #endregion
}
