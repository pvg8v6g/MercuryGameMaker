using GameLibrary.Enumerations;
using GameLibrary.Models.Areas;
using GameLibrary.Models.Artes;
using GameMaker.UX.Resources;

namespace GameMaker.UX.ViewModels.ArtesPage;

/// <summary>
/// A starting point for an arte: it sets the casting numbers, the effects and the hitboxes of a common kind of arte, so
/// a new one is a few changed numbers away from done. The name, icon, description, animations and projectiles are
/// left as they are. <see cref="Opens"/> are effects it shows even with nothing set yet (the states still need ticking),
/// and <see cref="FiresProjectile"/> makes a new projectile for it straight away.
/// </summary>
public sealed record ArteTemplate(string Name, string Description, string Glyph, Action<Arte> Apply, string[] Opens, bool FiresProjectile = false);

public static class ArteTemplates
{
    #region Constants

    private const int Tile = 48;

    #endregion

    #region Templates

    public static IReadOnlyList<ArteTemplate> All { get; } =
    [
        new("Strike", "A quick hit on the tile in front.", EngineIcons.Strike, x =>
        {
            Enemies(x, cost: 0, cast: 15, cooldown: 30);
            Damage(x, 1);
            InFront(x);
        }, [ArteFields.Damage]),

        new("Heavy Blow", "A slow, hard hit that knocks back and breaks casts.", EngineIcons.HeavyBlow, x =>
        {
            Enemies(x, cost: 15, cast: 45, cooldown: 300);
            Damage(x, 2);
            x.KnockBack = 1;
            x.BreaksCast = true;
            InFront(x);
        }, [ArteFields.Damage]),

        new("Flurry", "Four light hits in a row on the tile in front.", EngineIcons.MultipleHits, x =>
        {
            Enemies(x, cost: 10, cast: 20, cooldown: 180);
            Damage(x, 0.4);
            x.Hits = 4;
            x.HitInterval = 8;
            InFront(x);
        }, [ArteFields.Damage]),

        new("Area Burst", "Hits every enemy around the user.", EngineIcons.AreaBurst, x =>
        {
            Enemies(x, cost: 20, cast: 60, cooldown: 240);
            Damage(x, 1.2);
            Around(x);
            x.TargetsWanted = 2;
        }, [ArteFields.Damage]),

        new("Bolt", "Fires a projectile that hits the first enemy it touches. Its picture and path are set next.", EngineIcons.Projectile, x =>
        {
            Enemies(x, cost: 12, cast: 45, cooldown: 120);
            Damage(x, 1.2);
            x.Hitboxes.Add(new Area { OffsetX = 0, OffsetY = 0, Width = Tile, Height = Tile });
        }, [ArteFields.Damage], FiresProjectile: true),

        new("Heal", "Heals every ally around the user, the user included.", EngineIcons.Heal, x =>
        {
            Casting(x, EffectScope.Allies, cost: 15, cast: 60, cooldown: 180);
            Damage(x, -1);
            Around(x);
        }, [ArteFields.Damage]),

        new("Cure", "Takes the bad states off every ally around the user.", EngineIcons.Heal, x =>
        {
            Casting(x, EffectScope.Allies, cost: 10, cast: 45, cooldown: 300);
            x.RemoveNegativeStates = true;
            Around(x);
        }, [ArteFields.RemoveStates]),

        new("Self Buff", "Puts a state on the user. Tick the state under Add States.", EngineIcons.Buff, x =>
        {
            Casting(x, EffectScope.Self, cost: 10, cast: 30, cooldown: 600);
        }, [ArteFields.AddStates]),

        new("Curse", "Puts a state on the enemy in front. Tick the state under Add States.", EngineIcons.Curse, x =>
        {
            Enemies(x, cost: 10, cast: 45, cooldown: 300);
            InFront(x);
        }, [ArteFields.AddStates]),

        new("Taunt", "Draws the enemies around the user onto them. Tick a taunt state under Add States.", EngineIcons.Taunt, x =>
        {
            Enemies(x, cost: 5, cast: 20, cooldown: 600);
            x.Threat = 100;
            Around(x);
        }, [ArteFields.AddStates]),

        new("Damage Over Time Tick", "What a poison or burn state does every tick. Pick it as the state's Tick Arte: it lands on the holder only, with the numbers of whoever applied the state.", EngineIcons.Poison, x =>
        {
            Tick(x);
            x.HpDamage = 0.2;
        }, [ArteFields.Damage]),

        new("Healing Over Time Tick", "What a regeneration state does every tick. Pick it as the state's Tick Arte: it heals the holder only, with the numbers of whoever applied the state.", EngineIcons.Heal, x =>
        {
            Tick(x);
            x.HpDamage = -0.2;
            x.EffectScope = EffectScope.Allies;
        }, [ArteFields.Damage]),

        new("Blank", "Nothing at all: build it from scratch.", "", x => Enemies(x, cost: 0, cast: 60, cooldown: 0), [])
    ];

    #endregion

    #region Helpers

    /// <summary>
    /// Puts the casting, the hitboxes and the AI back to a new arte's, ready for a template. The effects are turned off
    /// by the page (each effect knows its own "off").
    /// </summary>
    public static void ClearBasics(Arte arte)
    {
        var fresh = new Arte();
        arte.EffectScope = fresh.EffectScope;
        arte.ArteUse = fresh.ArteUse;
        arte.Cost = fresh.Cost;
        arte.CastTime = fresh.CastTime;
        arte.Cooldown = fresh.Cooldown;
        arte.Threat = fresh.Threat;
        arte.TargetsWanted = fresh.TargetsWanted;
        arte.AiTiming = fresh.AiTiming;
        arte.Risky = fresh.Risky;
        arte.DirectionRotate = false;
        arte.Hitboxes.Clear();
        arte.HitboxesLeft.Clear();
        arte.HitboxesRight.Clear();
        arte.HitboxesUp.Clear();
    }

    private static void Enemies(Arte arte, int cost, int cast, int cooldown) => Casting(arte, EffectScope.Enemies, cost, cast, cooldown);

    private static void Casting(Arte arte, EffectScope scope, int cost, int cast, int cooldown)
    {
        arte.EffectScope = scope;
        arte.Cost = cost;
        arte.CastTime = cast;
        arte.Cooldown = cooldown;
    }

    // a state's tick: never cast, free and instant (a tick costs nothing anyway), no hitboxes since it lands on the holder
    private static void Tick(Arte arte)
    {
        Enemies(arte, cost: 0, cast: 0, cooldown: 0);
        arte.ArteUse = ItemUse.None;
        arte.Variance = 10;
    }

    private static void Damage(Arte arte, double power)
    {
        arte.HpDamage = power;
        arte.Variance = 10;
    }

    // the tile in front of the user, turning with them (the battle turns the down hitboxes for the other ways)
    private static void InFront(Arte arte)
    {
        arte.DirectionRotate = true;
        arte.Hitboxes.Add(new Area { OffsetX = 0, OffsetY = Tile, Width = Tile, Height = Tile });
    }

    // the eight tiles around the user and their own
    private static void Around(Arte arte)
    {
        arte.Hitboxes.Add(new Area { OffsetX = -Tile, OffsetY = -Tile, Width = Tile * 3, Height = Tile * 3 });
    }

    #endregion
}
