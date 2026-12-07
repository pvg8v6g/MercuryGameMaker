using System.Collections.Concurrent;
using System.Diagnostics;
using Windows.Foundation;
using Windows.System;
using GameEngine.Battle.Controllers;
using GameEngine.Interface;
using GameEngine.Models;
using GameEngine.Models.Battle;
using GameEngine.Scenes;
using GameEngine.Services.GameState;
using GameEngine.Services.Input;
using GameEngine.Services.Party;
using GameEngine.Services.Start;
using GameEngine.Systems;
using GameLibrary.Enumerations;
using GameLibrary.Models.Actions;
using GameLibrary.Models.Artes;
using GameLibrary.Models.Items;
using GameLibrary.Models.Modules;
using GameLibrary.Models.Movements;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Json;
using GameLibrary.Utilities.Collections;

namespace GameEngine.Battle;

/// <summary>
/// Runs the fight once an update while a battle is on and nothing pauses it. Each fighter's controller decides what it
/// does (the player for the leader, the AI for everyone else) through the actions here, so the rules are the same for
/// everyone: casting (a cast locks the caster in place and can't be cancelled), then either detonating at the user (the
/// arte's hitboxes laid out from the user's feet tile, turned the way they face) or firing the arte's projectiles, every
/// hit worked out by the hit calculator, Life, Threat, falling, and victory or defeat.
/// In an arte test (the Artes page's Test in Battle) the leader has the tested arte on its first key and Mana doesn't
/// count for it at all (an arte costing more than its whole pool still works), every cooldown is a quarter of a second,
/// everyone else stands still, and nobody
/// falls: a fighter whose Life runs out is back to full instead.
/// A projectile starts on the user's feet tile facing the way they face and walks its page's movement routes in order.
/// Its arte lands where it detonates, owned by the user with the numbers they had when it was fired, and it's removed.
/// </summary>
public class BattleRunner(
    IGameDataService gameDataService,
    IGameStateService gameStateService,
    IInputService inputService,
    HitboxSystem hitboxSystem,
    AnimationSystem animationSystem,
    MovementRouteSystem movementRouteSystem,
    BattleAttributes attributes,
    BattleStates states,
    BattleStateTester stateTester,
    PartyStates partyStates,
    HitCalculator hitCalculator,
    MovementSystem movementSystem,
    PlayerController playerController,
    AiController aiController,
    BattleHud battleHud,
    DebugOverlay debugOverlay,
    IJsonService jsonService,
    CharacterImageSystem characterImageSystem,
    PlayerSpawner playerSpawner,
    PartyService partyService,
    BattleDrops drops,
    VictoryScreen victoryScreen,
    GameOverScreen gameOverScreen,
    GameOverSequence gameOverSequence,
    MapAudio mapAudio,
    IStartService startService) : IBattleActions, IProjectileTargets
{
    #region Constants

    // the tiny cooldown after any arte, only so one key press can't fire two
    private const int GlobalCooldown = 8;

    // the pause between the last enemy falling and the battle ending
    private const int EndDelay = 60;

    // the same pause when drops are lying on the map: about 5 seconds to pick them up, and what's left is lost
    private const int PickupDelay = 300;

    // running away: the key is held this many updates (3 seconds) to fill the bar, and then it can still fail. Tuning values
    private const int FleeUpdates = 180;
    private const double FleeFailChance = 0.1;

    // a cast breaks once the damage taken during it passes the caster's Concentration times this. A tuning value: it's what
    // lets a mid Concentration fighter (Tavren) keep a cast through 3 or 4 ordinary hits
    private const double ConcentrationFactor = 2.0;

    // the one cooldown every item in the party shares: 15 seconds. A tuning value
    private const int ItemCooldownUpdates = 900;

    // every cooldown in an arte test (an arte's own, a target's, the items'): a quarter of a second, so it can be tried
    // again almost at once
    private const int TestCooldown = 15;

    // what's left of a taunted party member's damage to anyone but the taunter. A tuning value
    private const double TauntedDamage = 0.3;

    // how long the battle music takes to fade out once the last enemy has fallen
    private const double MusicFadeSeconds = 6.0;

    // how far a dash or a knock back carries a fighter in one update, in tiles
    private const double SlideTilesPerUpdate = 0.25;

    #endregion

    #region Fields

    private ActiveBattle? _battle;
    private int _endTimer;

    // how long the pause after the last enemy falls lasts: the full pickup time when anything dropped, whether or not it's
    // all taken sooner, otherwise the short pause
    private int _endWait = EndDelay;

    // the last enemy has fallen and the rewards are handed out
    private bool _won;

    // the victory screen is up (or was), and the battle ends once it's closed
    private bool _summarized;

    // the pickup time is over and the Victory banner has started
    private bool _bannerShown;

    // how long the party has held the flee key: it stops fighting while the bar fills, and the enemies don't
    private int _fleeProgress;

    // every party member on the field is down and the enemies aren't: the party lost, and that's final (a win can't follow)
    private bool _lost;

    // the game over screen is up (or was), and the defeat is settled once it's closed
    private bool _gameOver;

    // how the fight began, so a retry can put it all back: the party's Life and Mana, the money and the bag
    private readonly List<(BattleFighter fighter, int life, int mana)> _startStats = [];
    private int _startMoney;
    private readonly Dictionary<Guid, int> _startItems = [];
    private Dictionary<Guid, List<CarriedState>> _startStates = [];

    // what the win handed out, listed on the victory screen
    private readonly BattleRewards _rewards = new();

    private readonly List<BattleProjectile> _projectiles = [];

    // projectiles that went off and are done, kept on the map out of sight only until the arte's go-off animation that
    // plays on them has finished
    private readonly List<MapEntity> _spent = [];

    // the hits still to come of artes that land more than once, each on the spot of its first hit
    private readonly List<PendingHit> _pendingHits = [];

    // fighters being pushed or dashing across the field a little each update
    private readonly List<Slide> _slides = [];

    // a projectile image's top left when its feet stand on tile 0, 0 (unscaled), measured when the battle begins
    private readonly ConcurrentDictionary<string, Point> _standOffsets = [];

    #endregion

    #region Methods

    // called from the scene once an update while the battle map is up and the game isn't paused
    public void Update()
    {
        if (gameStateService.Battle is not { IsEnding: false, Fighters.Count: > 0 } battle) return;
        if (battle != _battle) Begin(battle);

        // TEST: F9 ends the battle straight away
        if (inputService.IsDown(VirtualKey.F9))
        {
            End(battle);
            return;
        }

        // the victory screen has the party's attention: the fight is over, and it ends the moment the screen closes
        if (_summarized)
        {
            if (!victoryScreen.IsActive) End(battle);
            return;
        }

        // the game over screen has the party's attention: the defeat is settled the moment it's closed
        if (_gameOver)
        {
            if (!gameOverScreen.IsActive) Settle(battle);
            return;
        }

        // the Victory banner has started: the battle map is frozen, nobody moves or fights, and the victory screen opens
        // when the banner is done
        if (_bannerShown)
        {
            CheckForEnd(battle);
            return;
        }

        // TEST: F5 to F8 put states on the fighters
        stateTester.Update(battle);

        UpdateFlee(battle);
        if (battle.IsEnding) return;

        UpdateProjectiles();
        UpdatePendingHits();
        UpdateSlides();
        if (battle.ItemCooldown > 0) battle.ItemCooldown--;
        foreach (var fighter in battle.Fighters) Tick(fighter);

        // a party that's running away doesn't fight: nobody on its side decides anything until the key is let go
        var fleeing = _fleeProgress > 0;
        foreach (var fighter in battle.Fighters.Where(x => !x.IsDown && !(fleeing && !x.IsEnemy))) fighter.Controller?.Update(fighter, this);

        Collect(battle);
        CheckForEnd(battle);
    }

    #endregion

    #region Battle Actions

    public IReadOnlyList<BattleFighter> Fighters => _battle?.Fighters ?? [];

    public double Tile => gameDataService.GridSize * gameDataService.ScaleFactor;

    // how long a cooldown lasts: as long as it says, or the short test one in an arte test
    private int Cooldown(int updates) => startService.ArteTest is null ? updates : TestCooldown;

    // an arte test's leader: Mana doesn't count, so an arte costing more than its whole pool can still be tried
    public bool IgnoresMana(BattleFighter fighter) => fighter.IsLeader && startService.ArteTest is not null;

    public bool IsOpponent(BattleFighter fighter, BattleFighter target) => target.OriginalTeam != fighter.Team;

    public bool CanUse(BattleFighter fighter, Arte arte)
    {
        return !fighter.IsDown && !(_fleeProgress > 0 && !fighter.IsEnemy) && fighter.Casting is null && fighter.GlobalCooldown <= 0 && !fighter.Cooldowns.ContainsKey(arte.Guid) && (IgnoresMana(fighter) || fighter.Stats.Mana >= arte.Cost) && !states.BlocksArtes(fighter) &&
               !(arte.CastTime > 0 && states.Seals(fighter)) && (arte.UserLifeBelow <= 0 || fighter.Stats.Life * 100 < fighter.Stats.MaxLife * arte.UserLifeBelow);
    }

    // an item is used where the fighter stands: it costs nothing but the item itself (it leaves the bag) and starts the
    // party's shared item cooldown. No cast, no lock. Only a free fighter can use one: not down, running, casting or stunned
    public void UseItem(BattleFighter fighter, int slot)
    {
        if (_battle is not { } battle || !CanUseItem(fighter, slot) || battle.ItemSlots[slot] is not { } item) return;

        // an item that's already gone (spent, or sold from a page mid fight) empties its slot and does nothing
        if (gameStateService.Items.GetValueOrDefault(item.Guid) <= 0)
        {
            ClearItem(battle, item);
            return;
        }

        partyService.ChangeItem(item.Guid, -1);
        if (gameStateService.Items.GetValueOrDefault(item.Guid) <= 0) ClearItem(battle, item);

        battle.ItemCooldown = battle.ItemCooldownTotal = Cooldown(ItemCooldownUpdates);
        animationSystem.Play(fighter.Body, item.CasterAnimation);
        LandItem(item, fighter);
    }

    public IReadOnlyList<Consumable?> ItemSlots => _battle?.ItemSlots ?? [];

    public bool CanUseItem(BattleFighter fighter, int slot)
    {
        if (_battle is not { } battle || fighter.IsEnemy || _won || _lost || battle.ItemSlots.ElementAtOrDefault(slot) is null) return false;
        return !fighter.IsDown && _fleeProgress <= 0 && fighter.Casting is null && !states.BlocksItems(fighter) && battle.ItemCooldown <= 0;
    }

    public bool ItemWouldHit(BattleFighter fighter, Consumable item, BattleFighter target)
    {
        var revives = item.ClearAllStates || item.RemoveStates.Contains(Incapacitated());
        return InScope(item.EffectScope, fighter, fighter.Team, target, revives) && Touches(target, ItemBoxes(item, fighter), item.EffectScope);
    }

    // an arte with projectiles is judged by a straight line as far as its projectiles step forward. Both that and an area
    // leave some give (the target can walk while it's on the way), so this is whether it's worth using, not a hit check
    public bool WouldHit(BattleFighter fighter, Arte arte, BattleFighter target, Direction facing)
    {
        var revives = arte.RemoveStates.Contains(Incapacitated());
        if (!InScope(arte.EffectScope, fighter, fighter.Team, target, revives)) return false;
        if (arte.BonusRequired && !MeetsBonus(arte, fighter, target)) return false;

        // an arte that takes its user to someone reaches anyone in range
        if (arte.UserMove is ArteMove.ToTarget or ArteMove.BehindTarget && IsOpponent(fighter, target)) return Distance(Feet(fighter), Feet(target)) <= (arte.MoveTiles + 0.5) * Tile;
        if (arte.UserMove == ArteMove.ToAlly && target != fighter && !IsOpponent(fighter, target)) return Distance(Feet(fighter), Feet(target)) <= (arte.MoveTiles + 0.5) * Tile;

        // projectiles placed at random could land anywhere, so any target in scope will do. Projectiles that never move
        // land around the user, so the arte's own hitboxes say, as for one without projectiles
        if (arte.Projectiles.Any(x => Routes(x).Any(route => route.Route.OfType<PlaceRandomlyMovement>().Any()))) return true;
        if (arte.Projectiles.Count > 0 && !ArteRoutes.StaysPut(arte)) return InFlightLine(fighter, arte, target, facing);

        Rect[] boxes = [.. Hitboxes(fighter.Body, arte, facing)];
        return Touches(target, boxes, arte.EffectScope) && (arte.DirectionRotate || WellInside(fighter, target, boxes, arte.EffectScope));
    }

    public void Walk(BattleFighter fighter, Direction direction)
    {
        if (fighter.IsDown || fighter.Body.State<BattleLockState>().CannotMove) return;

        movementSystem.Move(fighter.Body, direction);
    }

    // the sheet row picks the character, only the way it faces changes
    public void Face(BattleFighter fighter, Direction direction)
    {
        if (fighter.Body.State<BattleLockState>().Stunned) return;
        if (fighter.Body.GetModule<PositionModule>() is not { } position) return;

        position.Direction = (Direction) ((Math.Max(0, (int) position.Direction) / 4 * 4) + (int) direction);
    }

    public Point Feet(BattleFighter fighter)
    {
        var tile = FeetTile(fighter.Body);
        return new Point(tile.X + (Tile / 2.0), tile.Y + (Tile / 2.0));
    }

    #endregion

    #region Projectiles

    // every projectile of the arte leaves at once from the origin's feet tile, facing the way the origin faces. Each is
    // a fresh copy of the arte's projectile on the battle map, walking only its page's own movement routes: the page's
    // actions are taken off the copy, so the page runner never restarts them
    private void Fire(Arte arte, AttackerSnapshot attacker, MapEntity origin, Direction facing, int depth)
    {
        var scale = gameDataService.ScaleFactor;
        var feet = FeetTile(origin);
        var level = origin.GetModule<PositionModule>()?.Z ?? 0;
        foreach (var template in arte.Projectiles)
        {
            if (jsonService.Copy(template) is not { Pages.Count: > 0 } entity) continue;

            entity.Guid = Guid.NewGuid();
            var page = entity.Pages.OrderByDescending(x => x.Id).FirstOrDefault(x => x.Conditions.Count == 0) ?? entity.Pages.OrderByDescending(x => x.Id).First();
            var routes = page.Actions.OfType<EntityMovementAction>().Where(x => x.EntityId is null).ToArray();
            foreach (var each in entity.Pages)
            {
                each.Actions.Clear();
                each.RemembersPosition = false;
                if (each.Modules.OfType<PositionModule>().FirstOrDefault() is not { } position) continue;

                // the picture is lifted so its feet stand on the origin's feet tile, like a character on its tile
                var image = each.Modules.OfType<CharacterImageModule>().FirstOrDefault()?.ImageName;
                var offset = image is not null && _standOffsets.TryGetValue(image, out var known) ? known : default;
                position.X = feet.X + (offset.X * scale);
                position.Y = feet.Y + (offset.Y * scale);
                position.Z = level;
                position.Direction = (Direction) ((Math.Max(0, (int) position.Direction) / 4 * 4) + (int) facing);
            }

            var body = new MapEntity(entity) { ActivePage = page };
            var state = body.State<ProjectileState>();
            state.IsProjectile = true;
            state.Targets = this;
            gameStateService.MapEntities.Add(body);
            _projectiles.Add(new BattleProjectile(body, arte, attacker, routes, entity.DetonateOnContact, entity.DetonateAtRouteEnd, depth) { StandsInFor = ArteRoutes.Moves(template) ? null : origin });
        }
    }

    // once an update, after the systems moved everyone: what the routes asked for, contact, walls, and the next route
    private void UpdateProjectiles()
    {
        foreach (var body in _spent.Where(x => !animationSystem.IsPlaying(x)).ToArray())
        {
            gameStateService.MapEntities.Remove(body);
            _spent.Remove(body);
        }

        foreach (var projectile in _projectiles.ToArray())
        {
            if (projectile.IsGone) continue;

            // its hitboxes are placed by the systems, so it does nothing on the update it was fired
            if (projectile.Updates++ == 0) continue;

            UpdateProjectile(projectile);
        }

        _projectiles.RemoveAll(x => x.IsGone);
    }

    private void UpdateProjectile(BattleProjectile projectile)
    {
        var body = projectile.Body;
        var state = body.State<ProjectileState>();

        // Hit, Activate Arte and Activate Random Arte steps: each lands here and the projectile keeps going
        while (state.Landings.TryDequeue(out var arteId))
        {
            if (arteId is { } id) Activate(projectile, id);
            else Hit(projectile);
        }

        if (projectile.IsGone) return;

        // a contact projectile goes off with the full arte on the first fighter it touches, or on a wall it flies into.
        // One with another route after the one it's on lands there and carries on with that route instead (a bolt that
        // chains on from its first target): its contact is spent, and from then on it only lands at its own steps
        if (projectile.Contact != ContactTarget.None && !projectile.ContactSpent)
        {
            if (Contacted(projectile) is { } touched)
            {
                if (projectile.RouteIndex + 1 < projectile.Routes.Count)
                {
                    projectile.ContactSpent = true;
                    state.Touched.Add(touched.Body);
                    Hit(projectile);
                    movementRouteSystem.Start(body, projectile.Routes[++projectile.RouteIndex]);
                    return;
                }

                GoOff(projectile, true);
                return;
            }

            if (HitsWall(projectile))
            {
                GoOff(projectile, true);
                return;
            }
        }

        // a Move Toward Fighter step with nobody to go for: it goes away without landing
        if (state.Fizzled)
        {
            Remove(projectile);
            return;
        }

        // the Detonate step, and the safety net: a projectile that ran out of routes goes off wherever it stopped. Either
        // way a contact projectile that touched nobody only goes away, unless it's set to detonate at its route's end. One
        // whose contact is spent has landed already: its Detonate step lands again, and running out of routes only ends it
        var lands = projectile.Contact == ContactTarget.None || projectile.DetonatesAtEnd;
        if (state.Detonated) GoOff(projectile, lands || projectile.ContactSpent);
        else if (!NextRoute(projectile)) GoOff(projectile, lands && !projectile.ContactSpent);
    }

    // the projectile's own arte lands where it is, and the fighters it lands on count as touched for New Only
    private void Hit(BattleProjectile projectile)
    {
        PlayArteAnimation(projectile.Body, projectile.Arte, projectile.Arte.CasterAnimation);
        var touched = projectile.Body.State<ProjectileState>().Touched;
        foreach (var target in Detonate(projectile.Arte, projectile.Attacker, projectile.Body, Facing(projectile.Body), reachFrom: projectile.StandsInFor)) touched.Add(target.Body);
    }

    // keeps the projectile on a route: the one it's on, or the next of its page's routes. False when none are left
    private bool NextRoute(BattleProjectile projectile)
    {
        if (projectile.RouteIndex >= 0 && projectile.RouteIndex < projectile.Routes.Count && movementRouteSystem.IsFollowing(projectile.Body, projectile.Routes[projectile.RouteIndex])) return true;
        if (++projectile.RouteIndex >= projectile.Routes.Count) return false;

        movementRouteSystem.Start(projectile.Body, projectile.Routes[projectile.RouteIndex]);
        return true;
    }

    // the arte the projectile belongs to lands where it is (full), or it just goes away (empty), and it's removed. Going
    // off full plays the arte's go-off animation on the projectile in place of whatever it played as it flew, and the
    // projectile stays where it went off, out of sight and still, until that animation is done
    private void GoOff(BattleProjectile projectile, bool full)
    {
        if (!full)
        {
            Remove(projectile);
            return;
        }

        Detonate(projectile.Arte, projectile.Attacker, projectile.Body, Facing(projectile.Body), reachFrom: projectile.StandsInFor);
        var body = projectile.Body;
        foreach (var playing in body.State<AnimationState>().Playing.ToArray()) animationSystem.Stop(body, playing);
        if (PlayArteAnimation(body, projectile.Arte, projectile.Arte.CasterAnimation) is null)
        {
            Remove(projectile);
            return;
        }

        projectile.IsGone = true;
        body.State<RouteState>().Route = null;
        var appearance = body.State<AppearanceState>();
        appearance.Opacity = appearance.TargetOpacity = 0;
        appearance.OpacityPerUpdate = 0;
        _spent.Add(body);
    }

    private void ClearSpent()
    {
        foreach (var body in _spent) gameStateService.MapEntities.Remove(body);
        _spent.Clear();
    }

    // an activated arte is owned by the projectile's attacker and costs nothing, with no cast and no cooldown. Its User
    // States go on the attacker while they're up. One with projectiles of its own fires them from here (a bomb bursting
    // into fragments), as deep as ArteChains.MaxDepth. A chain that goes deeper is cut off here, and that's reported so a
    // designer isn't left wondering why it stopped
    private void Activate(BattleProjectile projectile, Guid arteId)
    {
        if (gameDataService.Artes.ById(arteId) is not { } arte) return;

        var owner = projectile.Attacker.Source;
        if (!owner.IsDown)
        {
            foreach (var id in arte.UserStates) states.Add(owner, id, projectile.Attacker);
        }

        var facing = Facing(projectile.Body);
        if (arte.Projectiles.Count == 0)
        {
            PlayArteAnimation(projectile.Body, arte, arte.CasterAnimation);
            Detonate(arte, projectile.Attacker, projectile.Body, facing, reachFrom: projectile.StandsInFor);
        }
        else if (projectile.Depth < ArteChains.MaxDepth) Fire(arte, projectile.Attacker, projectile.Body, facing, projectile.Depth + 1);
        else Debug.WriteLine($"Arte chain cut off: '{arte.Name}' was activated {ArteChains.MaxDepth} projectiles deep from '{projectile.Arte.Name}', so its projectiles were not fired (the limit is {ArteChains.MaxDepth}).");
    }

    private void Remove(BattleProjectile projectile)
    {
        projectile.IsGone = true;
        gameStateService.MapEntities.Remove(projectile.Body);
    }

    // Move Toward Fighter: the nearest standing fighter on the step's side (counted from the side of whoever fired the
    // projectile), within its tiles of the projectile. Never the one who fired it, nobody who can't be targeted, and with
    // New Only nobody it has gone for or landed on already
    MapEntity? IProjectileTargets.Nearest(MapEntity body, MoveTowardFighterMovement step)
    {
        if (_projectiles.FirstOrDefault(x => x.Body == body) is not { } projectile) return null;

        var touched = body.State<ProjectileState>().Touched;
        var team = projectile.Attacker.Team;
        var tile = FeetTile(body);
        var from = new Point(tile.X + (Tile / 2.0), tile.Y + (Tile / 2.0));
        return Fighters
            .Where(x => !x.IsDown && x != projectile.Attacker.Source && !states.CantBeTargeted(x))
            .Where(x => step.Side switch
            {
                FighterSide.Enemies => x.OriginalTeam != team,
                FighterSide.Allies => x.OriginalTeam == team,
                _ => true
            })
            .Where(x => !step.NewOnly || !touched.Contains(x.Body))
            .Where(x => step.Tiles <= 0 || Distance(from, Feet(x)) <= (step.Tiles + 0.5) * Tile)
            .MinBy(x => Distance(from, Feet(x)))?.Body;
    }

    bool IProjectileTargets.IsStanding(MapEntity body) => Fighters.Any(x => x.Body == body && !x.IsDown);

    // a fighter it detonates on, touched anywhere between last update and this one so a fast projectile can't skip one.
    // Teams are from the side of the fighter who fired it, it never goes off on that fighter, and it passes through
    // the fighters it ignores (and anyone who's down)
    private BattleFighter? Contacted(BattleProjectile projectile)
    {
        if (Bounds(projectile.Body) is not { } now) return null;

        if (projectile.Body.State<ProjectileState>() is { Jumped: true } jumped)
        {
            jumped.Jumped = false;
            projectile.LastBounds = null;
        }

        var swept = now;
        if (projectile.LastBounds is { } last) swept.Union(last);
        projectile.LastBounds = now;

        var team = projectile.Attacker.Team;
        return Fighters.FirstOrDefault(fighter =>
            !fighter.IsDown &&
            fighter != projectile.Attacker.Source &&
            projectile.Contact switch
            {
                ContactTarget.Enemies => fighter.OriginalTeam != team,
                ContactTarget.Allies => fighter.OriginalTeam == team,
                _ => true
            } &&
            hitboxSystem.Main(fighter.Body) is { } feet &&
            feet.Collide(swept.X, swept.Y, swept.Width, swept.Height));
    }

    // a collision area on its level (the walls around the field) under the front half of any of its hitboxes, the half
    // facing the way it flies. A wall behind it doesn't count: a projectile's hitbox reaches up past the tile it's fired
    // from, so one fired down by a fighter backed against a north wall starts with that wall under its back half
    private bool HitsWall(BattleProjectile projectile)
    {
        if (projectile.Body.GetModule<PositionModule>() is not { } position) return false;

        var level = HitboxSystem.Level(position);
        var facing = Facing(projectile.Body);
        var fronts = hitboxSystem.PlacedOf(projectile.Body).Select(box => FrontHalf(box, facing)).ToArray();
        var scale = gameDataService.ScaleFactor;
        return gameStateService.MapAreas.Any(area =>
            area.AreaType == MapAreaType.Collision && area.Level == level && area.Blocks(facing) &&
            fronts.Any(front => front.X < (area.OffsetX + area.Width) * scale && area.OffsetX * scale < front.X + front.Width &&
                                front.Y < (area.OffsetY + area.Height) * scale && area.OffsetY * scale < front.Y + front.Height));
    }

    private static Rect FrontHalf(MapHitbox box, Direction facing) => facing switch
    {
        Direction.Up => new Rect(box.X, box.Y, box.Width, box.Height / 2),
        Direction.Left => new Rect(box.X, box.Y, box.Width / 2, box.Height),
        Direction.Right => new Rect(box.X + (box.Width / 2), box.Y, box.Width / 2, box.Height),
        _ => new Rect(box.X, box.Y + (box.Height / 2), box.Width, box.Height / 2)
    };

    // all of the entity's hitboxes where they are now, its feet tile when it has none
    private Rect? Bounds(MapEntity body)
    {
        Rect? bounds = null;
        foreach (var box in hitboxSystem.PlacedOf(body))
        {
            var rect = new Rect(box.X, box.Y, box.Width, box.Height);
            if (bounds is { } sofar) rect.Union(sofar);
            bounds = rect;
        }

        if (bounds is not null) return bounds;

        var feet = FeetTile(body);
        return new Rect(feet.X, feet.Y, Tile, Tile);
    }

    // the AI's area rule: a tile in from the edge, so the target would still be caught a tile farther out. An area that only
    // reaches one tile loses nothing
    private bool WellInside(BattleFighter fighter, BattleFighter target, Rect[] boxes, EffectScope scope)
    {
        if (scope is EffectScope.Self or EffectScope.Party || boxes.Length == 0) return true;
        if (hitboxSystem.Main(target.Body) is not { } body) return false;

        var feet = FeetTile(fighter.Body);
        var reach = boxes.Max(x => Math.Max(Math.Max(feet.X - x.Left, x.Right - (feet.X + Tile)), Math.Max(feet.Y - x.Top, x.Bottom - (feet.Y + Tile))));
        if (reach <= Tile * 1.25) return true;

        var me = Feet(fighter);
        var them = Feet(target);
        var (dx, dy) = (them.X - me.X, them.Y - me.Y);
        var farthest = Math.Max(Math.Abs(dx), Math.Abs(dy));
        if (farthest < 1) return true;

        var (outX, outY) = (dx / farthest * Tile, dy / farthest * Tile);
        return boxes.Any(box => body.Collide(box.X - outX, box.Y - outY, box.Width, box.Height));
    }

    // the AI's guess for an arte with projectiles: a tile-wide line from the fighter's feet tile, the way it
    // faces, as long as the farthest projectile steps forward in its routes (one tile at least). A long flight is easy to
    // walk out of, so a range of 6 tiles or more counts 2 less, 4 or 5 counts 1 less, and 3 or less loses nothing
    private bool InFlightLine(BattleFighter fighter, Arte arte, BattleFighter target, Direction facing)
    {
        if (hitboxSystem.Main(target.Body) is not { } body) return false;

        var steps = arte.Projectiles
            .Select(projectile => projectile.Pages.SelectMany(x => x.Actions).OfType<EntityMovementAction>().SelectMany(x => x.Route).OfType<StepForwardMovement>().Sum(x => x.Steps))
            .DefaultIfEmpty(0)
            .Max();
        var tiles = steps * gameDataService.StepSize * gameDataService.ScaleFactor / Tile;
        var reach = Math.Max(1, tiles - (tiles >= 5.5 ? 2 : tiles >= 3.5 ? 1 : 0)) * Tile;
        var feet = FeetTile(fighter.Body);
        var line = facing switch
        {
            Direction.Up => new Rect(feet.X, feet.Y - reach, Tile, reach + Tile),
            Direction.Left => new Rect(feet.X - reach, feet.Y, reach + Tile, Tile),
            Direction.Right => new Rect(feet.X, feet.Y, reach + Tile, Tile),
            _ => new Rect(feet.X, feet.Y, Tile, reach + Tile)
        };

        return body.Collide(line.X, line.Y, line.Width, line.Height);
    }

    private static IEnumerable<EntityMovementAction> Routes(GameLibrary.Models.Entity projectile) => projectile.Pages.SelectMany(x => x.Actions).OfType<EntityMovementAction>();

    // the sheets of every projectile the fighters' artes can fire (and the artes those activate), measured so the
    // pictures show and stand on their tile from the first shot
    private async Task MeasureProjectiles(IEnumerable<Arte> artes)
    {
        var seen = new HashSet<Guid>();
        var waiting = new Queue<Arte>(artes);
        var images = new HashSet<string>();
        while (waiting.TryDequeue(out var arte))
        {
            if (!seen.Add(arte.Guid)) continue;

            foreach (var page in arte.Projectiles.SelectMany(x => x.Pages))
            {
                foreach (var image in page.Modules.OfType<CharacterImageModule>().Select(x => x.ImageName).OfType<string>()) images.Add(image);

                var activated = ArteRoutes.Activated(page.Actions.OfType<EntityMovementAction>().SelectMany(x => x.Route));
                foreach (var id in activated)
                {
                    if (gameDataService.Artes.ById(id) is { } next) waiting.Enqueue(next);
                }
            }
        }

        foreach (var image in images.Where(x => !_standOffsets.ContainsKey(x)))
        {
            await characterImageSystem.Measure(image);
            var (x, y) = await playerSpawner.StandOnTile(image, 0, 0);
            _standOffsets[image] = new Point(x, y);
        }
    }

    #endregion

    #region Private Methods

    // the first update of a battle: everyone's keys and who drives them, nothing on cooldown
    private void Begin(ActiveBattle battle)
    {
        _battle = battle;
        _endTimer = 0;
        _won = false;
        _summarized = false;
        _bannerShown = false;
        gameStateService.IsFrozen = false;
        _lost = false;
        _gameOver = false;
        _fleeProgress = 0;
        _endWait = EndDelay;
        _rewards.Clear();
        Remember(battle);
        partyStates.CarryIn(battle.Fighters);
        AddStartStates(battle);
        _projectiles.Clear();
        ClearSpent();
        _pendingHits.Clear();
        _slides.Clear();
        drops.Clear();
        playerController.Reset();
        FillItemSlots(battle);
        foreach (var fighter in battle.Fighters)
        {
            fighter.Slots = SlotsFor(fighter);
            // an arte test's other fighters are dummies: no controller, so they never move or fight back
            fighter.Controller = fighter.IsLeader ? playerController : startService.ArteTest is null ? aiController : null;
        }

        _ = MeasureProjectiles(battle.Fighters.SelectMany(x => x.Slots).OfType<Arte>());
    }

    // every fighter starts the battle with its Battle Start States (a boss's resist state, say), on top of whatever the
    // party carried in. They go on like any other state, so they can still be resisted and one already held isn't doubled
    private void AddStartStates(ActiveBattle battle)
    {
        foreach (var fighter in battle.Fighters)
        foreach (var id in fighter.Stats.States)
            states.Add(fighter, id, attributes.Snapshot(fighter));
    }

    // the item keys start with the first consumables in the bag that can be used in battle, in the Items list's order. The
    // menu will let the player choose later
    private void FillItemSlots(ActiveBattle battle)
    {
        Array.Clear(battle.ItemSlots);
        battle.ItemCooldown = 0;
        battle.ItemCooldownTotal = 0;

        var usable = gameDataService.Consumables
            .Where(x => (x.ItemUse is ItemUse.Anywhere or ItemUse.BattleOnly) && gameStateService.Items.GetValueOrDefault(x.Guid) > 0)
            .Take(battle.ItemSlots.Length)
            .ToArray();
        for (var i = 0; i < usable.Length; i++) battle.ItemSlots[i] = usable[i];
    }

    // the last of an item is used: every key holding it empties, and the cooldown carries on
    private static void ClearItem(ActiveBattle battle, Consumable item)
    {
        for (var i = 0; i < battle.ItemSlots.Length; i++)
        {
            if (battle.ItemSlots[i] == item) battle.ItemSlots[i] = null;
        }
    }

    // the item lands around the user: its hitboxes (drawn facing down, and they don't turn) from the user's feet tile,
    // on whoever its scope lets it touch, the user included
    private void LandItem(Consumable item, BattleFighter user)
    {
        if (_battle is not { } battle) return;

        var attacker = attributes.Snapshot(user);
        var boxes = ItemBoxes(item, user);
        debugOverlay.FlashArteHitboxes(boxes.Select(x => (x.X, x.Y, x.Width, x.Height)));

        var revives = item.ClearAllStates || item.RemoveStates.Contains(Incapacitated());
        var targets = battle.Fighters.Where(x => InScope(item.EffectScope, user, attacker.Team, x, revives) && Touches(x, boxes, item.EffectScope)).ToArray();
        foreach (var target in targets)
        {
            animationSystem.Play(target.Body, item.TargetAnimation);
            LandItemOn(item, attacker, target);
        }
    }

    private Rect[] ItemBoxes(Consumable item, BattleFighter user)
    {
        var scale = gameDataService.ScaleFactor;
        var feet = FeetTile(user.Body);
        return item.Hitboxes.Select(x => new Rect(feet.X + (x.OffsetX * scale), feet.Y + (x.OffsetY * scale), x.Width * scale, x.Height * scale)).ToArray();
    }

    // one item landing on one fighter: states first (a revive brings the fallen back before anything heals them), then Life
    // and Mana. An item never misses, ignores Defense, Power and elements, and never crits: it's a flat amount plus a
    // percent of the target's maximum, spread by Variance. Negative restores, as everywhere else
    private void LandItemOn(Consumable item, AttackerSnapshot attacker, BattleFighter target)
    {
        var wasDown = target.IsDown;
        if (item.ClearAllStates)
        {
            target.States.Clear();
            if (target.IsDown) GetUp(target);
        }

        foreach (var id in item.RemoveStates)
        {
            if (id != Incapacitated()) states.Remove(target, id);
            else if (target.IsDown) GetUp(target);
        }

        if (item.RemoveNegativeStates) states.RemoveNegative(target);
        foreach (var id in item.AddStates) states.Add(target, id, attacker, item.StateChances.GetValueOrDefault(id, 100));

        // a revive that heals nothing still gets them up with 1 Life
        if (wasDown && !target.IsDown && target.Stats.Life <= 0) target.Stats.Life = 1;

        var stats = target.Stats;
        var lifeChange = 0;
        if (item.HpDamage != 0 || item.HpPercent != 0)
        {
            var amount = ItemAmount(item, item.HpDamage, item.HpPercent, stats.MaxLife);
            var before = stats.Life;
            stats.Life = Math.Clamp(stats.Life - amount, 0, stats.MaxLife);
            var change = before - stats.Life;
            attacker.Source.Threat += change > 0 ? change : -change * 0.5;
            if (amount >= 0) battleHud.Popup(change.ToString(), Head(target), HudPopupKind.Damage);
            else battleHud.Popup((-change).ToString(), Head(target), HudPopupKind.Heal);
            lifeChange = change;
        }

        if (item.ManaDamage != 0 || item.ManaPercent != 0)
        {
            var amount = ItemAmount(item, item.ManaDamage, item.ManaPercent, stats.MaxMana);
            var before = stats.Mana;
            stats.Mana = Math.Clamp(stats.Mana - amount, 0, stats.MaxMana);
            var change = before - stats.Mana;
            if (change != 0) battleHud.Popup($"{(change < 0 ? "+" : "-")}{Math.Abs(change)} {gameDataService.GameSettings.ManaName}", Head(target), change < 0 ? HudPopupKind.Heal : HudPopupKind.Damage);
        }

        if (stats.Life <= 0 && !target.IsDown) Fall(target);
        if (lifeChange > 0) TakeCastDamage(target, lifeChange);
    }

    // flat plus a percent of the maximum, then spread by the item's Variance (never more than half either way)
    private static int ItemAmount(Consumable item, int flat, int percent, int maximum)
    {
        var value = flat + (percent / 100.0 * maximum);
        var variance = Math.Clamp(item.Variance / 100.0, 0, 0.5);
        value *= 1 + (((Random.Shared.NextDouble() * 2) - 1) * variance);
        return (int) Math.Round(value);
    }

    // slot 0 is the weapon's attack, then the artes the fighter knows, in the order they were learned
    private Arte?[] SlotsFor(BattleFighter fighter)
    {
        var slots = new Arte?[PlayerController.SlotKeys.Length];
        var known = new List<Guid>();
        if (fighter.Stats.Equipment.GetValueOrDefault("Weapon")?.Id is { } weaponId &&
            gameDataService.Equipment.ById(weaponId)?.Arte is { } weaponArte) known.Add(weaponArte);

        // an arte test puts the tested arte on the leader's first key
        if (fighter.IsLeader && startService.ArteTest is { } test) known.Insert(0, test.ArteId);

        known.AddRange(fighter.Stats.Artes);
        known.AddRange(fighter.Stats.ConditionalArtes.Where(x => Learned(fighter, x)).Select(x => x.ArteGuid).OfType<Guid>());

        var artes = known.Distinct().Select(id => gameDataService.Artes.ById(id)).OfType<Arte>().Take(slots.Length).ToArray();
        for (var i = 0; i < artes.Length; i++) slots[i] = artes[i];
        return slots;
    }

    // a conditional arte is known once every condition is met. In battle only Level conditions are checked, against the
    // fighter's own level (an enemy learns its stronger artes as it grows); any other kind of condition keeps it unknown
    private static bool Learned(BattleFighter fighter, GameLibrary.Models.Fighter.FighterArte arte)
    {
        return arte.Conditions.All(x => x is GameLibrary.Models.Conditions.LevelCondition level && fighter.Stats.Level >= level.Level);
    }

    // cooldowns run down and casts finish
    private void Tick(BattleFighter fighter)
    {
        if (fighter.GlobalCooldown > 0) fighter.GlobalCooldown--;
        foreach (var (id, (left, total)) in fighter.Cooldowns.ToArray())
        {
            if (left <= 1) fighter.Cooldowns.Remove(id);
            else fighter.Cooldowns[id] = (left - 1, total);
        }

        TickStates(fighter);
        UpdateCastAnimation(fighter);

        if (fighter.Casting is not { } arte || fighter.IsDown) return;
        if (--fighter.CastLeft > 0) return;

        fighter.Casting = null;
        Lock(fighter, false);
        Release(fighter, arte);
    }

    // states wear down, and the ones due activate their Tick Arte on the holder, owned by whoever applied the state
    private void TickStates(BattleFighter fighter)
    {
        if (fighter.IsDown) return;

        foreach (var each in states.Update(fighter))
        {
            if (fighter.IsDown) return;

            // the state's animation plays on the holder every tick, whether or not there's an arte to go with it
            if (each.State.TickAnimation != Guid.Empty) animationSystem.Play(fighter.Body, each.State.TickAnimation);
            if (gameDataService.Artes.ById(each.State.TickArte) is { } arte) Detonate(arte, each.Attacker, fighter.Body, Facing(fighter), fighter);
        }

        // holding a stun-lock state means doing nothing: no walking or turning (see BattleLockState), and no artes unless
        // the state allows them, which also breaks a cast in progress
        var lockState = fighter.Body.State<BattleLockState>();
        lockState.Stunned = !fighter.IsDown && states.IsStunned(fighter);
        fighter.Body.State<MovementState>().SpeedFactor = states.SpeedFactor(fighter);

        // a team-changing state puts the fighter on its side for as long as it lasts, and the AI drives a leader that's
        // charmed, confused or afraid
        fighter.Team = states.TeamOf(fighter);
        if (fighter.IsLeader) fighter.Controller = states.AiControlled(fighter) ? aiController : playerController;
        if (fighter.Casting is not null && states.BlocksArtes(fighter))
        {
            fighter.Casting = null;
            Lock(fighter, false);
        }
    }

    // ready: not casting, not on cooldown, and enough Mana. The Mana is paid when the cast starts
    public void Use(BattleFighter fighter, Arte arte)
    {
        if (!CanUse(fighter, arte)) return;

        if (!IgnoresMana(fighter)) fighter.Stats.Mana -= arte.Cost;
        fighter.GlobalCooldown = GlobalCooldown;
        // an arte test gives every arte the same short cooldown, even one with none of its own
        var cooldown = startService.ArteTest is null ? arte.Cooldown : TestCooldown;
        if (cooldown > 0) fighter.Cooldowns[arte.Guid] = (cooldown, cooldown);

        // acting ends the states that end on acting (Hidden)
        states.EndOnAction(fighter);

        // the fighter's states can speed its casts up (Charged)
        var cast = arte.CastTime <= 0 ? 0 : (int) Math.Round(arte.CastTime * states.CastSpeed(fighter));
        if (cast <= 0)
        {
            Release(fighter, arte);
            return;
        }

        fighter.Casting = arte;
        fighter.CastLeft = fighter.CastTotal = cast;
        fighter.CastDamage = 0;
        fighter.CastAnimation = animationSystem.Play(fighter.Body, CastAnimation(arte));
        Lock(fighter, true);
    }

    // the arte's own cast animation, else its first element's that has one, else the game's generic one. It plays as
    // drawn whichever way the caster faces (a ring at the feet looks the same every way), never turned like the arte
    private Guid? CastAnimation(Arte arte) =>
        arte.CastAnimation
        ?? arte.Elements.Select(id => gameDataService.Elements.ById(id)?.CastAnimation).FirstOrDefault(x => x is not null)
        ?? gameDataService.GameSettings.CastAnimation;

    // the cast animation loops for as long as the cast lasts, and stops the moment it's over (done, broken, or fallen)
    private void UpdateCastAnimation(BattleFighter fighter)
    {
        if (fighter.CastAnimation is not { } playing) return;

        if (fighter.Casting is not { } arte || fighter.IsDown)
        {
            animationSystem.Stop(fighter.Body, playing);
            fighter.CastAnimation = null;
            return;
        }

        if (!animationSystem.IsPlaying(fighter.Body, playing)) fighter.CastAnimation = animationSystem.Play(fighter.Body, CastAnimation(arte));
    }

    // the cast is done: an arte with projectiles fires all of them and does nothing else, one without lands at the user
    private void Release(BattleFighter user, Arte arte)
    {
        // the cast animation gives way to the arte's own, which plays as it goes off
        if (user.CastAnimation is { } casting) animationSystem.Stop(user.Body, casting);
        user.CastAnimation = null;

        // an arte with projectiles goes off where they go off, so its go-off animation plays on them then, not here
        if (arte.Projectiles.Count == 0) PlayArteAnimation(user.Body, arte, arte.CasterAnimation);

        // the arte's own Threat, for tanks and Threat drops. Nobody goes below none
        user.Threat = Math.Max(0, user.Threat + arte.Threat);

        var attacker = attributes.Snapshot(user);
        foreach (var id in arte.UserStates) states.Add(user, id, attacker);

        // every move but a dash happens first, so the arte lands from where the user ends up
        if (arte.UserMove is not (ArteMove.None or ArteMove.Forward)) MoveUser(user, arte);

        var facing = Facing(user);
        if (arte.Projectiles.Count > 0) Fire(arte, attacker, user.Body, facing, 0);
        else Detonate(arte, attacker, user.Body, facing);

        if (arte.UserMove == ArteMove.Forward) MoveUser(user, arte);
    }

    // the arte lands at the origin (the user, or a projectile): its hitboxes from the origin's feet tile, turned the
    // way it faces, owned by the attacker. Landing never fires projectiles, only casting or activating an arte does.
    // A projectile that stands in for its user reaches up from the user's body (reachFrom). Returns the fighters it landed on
    private BattleFighter[] Detonate(Arte arte, AttackerSnapshot attacker, MapEntity origin, Direction facing, BattleFighter? holder = null, MapEntity? reachFrom = null)
    {
        return DetonateAt(arte, attacker, FeetTile(origin), PushUp(reachFrom ?? origin, arte, facing), facing, holder, true);
    }

    // the arte lands with its hitboxes drawn from a feet tile (pushY lifts the up hitboxes to the body). The first hit of
    // an arte that lands more than once books the rest, on this same spot
    private BattleFighter[] DetonateAt(Arte arte, AttackerSnapshot attacker, Point feet, double pushY, Direction facing, BattleFighter? holder, bool first)
    {
        if (_battle is not { } battle) return [];

        var boxes = Hitboxes(feet, pushY, arte, facing).ToArray();
        debugOverlay.FlashArteHitboxes(boxes.Select(x => (x.X, x.Y, x.Width, x.Height)));
        var revives = arte.RemoveStates.Contains(Incapacitated());
        // a state's tick lands on the fighter holding the state, whatever the arte's scope says
        var targets = holder is not null
            ? new[] { holder }
            : battle.Fighters.Where(x => InScope(arte.EffectScope, attacker.Source, attacker.Team, x, revives) && Touches(x, boxes, arte.EffectScope) && (!arte.BonusRequired || MeetsBonus(arte, attacker.Source, x))).ToArray();
        foreach (var target in targets)
        {
            // the target animation plays as drawn on the target, whichever way the arte faces: never turned or moved
            animationSystem.Play(target.Body, arte.TargetAnimation);
            Land(arte, attacker, target, holder is null ? feet : null);
        }

        if (holder is not null) return targets;

        if (first && arte.Hits > 1) _pendingHits.Add(new PendingHit(arte, attacker, feet, pushY, facing) { Left = arte.Hits - 1, Wait = arte.HitInterval });
        return targets;
    }

    // the later hits of artes that land more than once. They stop when their user falls
    private void UpdatePendingHits()
    {
        foreach (var hit in _pendingHits.ToArray())
        {
            if (hit.Attacker.Source.IsDown)
            {
                _pendingHits.Remove(hit);
                continue;
            }

            if (--hit.Wait > 0) continue;

            DetonateAt(hit.Arte, hit.Attacker, hit.Feet, hit.PushY, hit.Facing, null, false);
            hit.Wait = hit.Arte.HitInterval;
            if (--hit.Left <= 0) _pendingHits.Remove(hit);
        }
    }

    // whether the arte's bonus applies to the target. No condition always passes
    private bool MeetsBonus(Arte arte, BattleFighter user, BattleFighter target) => arte.BonusCondition switch
    {
        ArteBonus.TargetLowLife => target.Stats.Life * 100 < target.Stats.MaxLife * arte.BonusLifePercent,
        ArteBonus.UserLowLife => user.Stats.Life * 100 < user.Stats.MaxLife * arte.BonusLifePercent,
        ArteBonus.TargetHasState => arte.BonusStates.Any(x => states.Has(target, x)),
        _ => true
    };

    // what the arte's effects change about its hit on one target: its bonus, missing-Life scaling and crit chance
    private HitModifiers Modifiers(Arte arte, AttackerSnapshot attacker, BattleFighter target)
    {
        var multiplier = 1.0;
        var crits = arte.AlwaysCrits;
        if (arte.BonusCondition != ArteBonus.None && MeetsBonus(arte, attacker.Source, target))
        {
            multiplier *= arte.BonusDamage;
            crits |= arte.BonusCrits;
        }

        var scaled = arte.MissingLifeScaling switch
        {
            MissingLifeScaling.User => attacker.Source,
            MissingLifeScaling.Target => target,
            _ => null
        };
        if (scaled is { Stats.MaxLife: > 0 } who) multiplier *= 1 + ((1 - (who.Stats.Life / (double) who.Stats.MaxLife)) * arte.MissingLifeBonus / 100.0);

        return new HitModifiers(multiplier, arte.CritBonus, crits);
    }

    // from is the top left of the tile the hit came from (the user, or the projectile that detonated), and null for a
    // state's tick, which never counts as from behind
    private void Land(Arte arte, AttackerSnapshot attacker, BattleFighter target, Point? from)
    {
        // once the hit lands: states are removed (a revive brings the fighter back first) and then added, so they count
        // toward the arte's own damage
        var outcome = hitCalculator.Resolve(arte, attacker, target, () => ApplyStates(arte, attacker, target), from is { } spot && IsBehind(target, spot), tick: from is null, Modifiers(arte, attacker, target));
        if (outcome.Missed)
        {
            battleHud.Popup("Miss", Head(target), HudPopupKind.Miss);
            return;
        }

        // a taunted party member isn't forced to do anything, but hurts anyone else far less (a state's tick isn't aimed)
        if (outcome.LifeChange > 0 && from is not null && !attacker.Source.IsEnemy && states.TauntedBy(attacker.Source) is { } taunter && taunter != target)
        {
            outcome = outcome with { LifeChange = (int) Math.Round(outcome.LifeChange * TauntedDamage) };
        }

        // the target's states: how much of the damage it takes (a shield, Invincible, Marked), and the part a bodyguard
        // takes for it
        if (outcome.LifeChange > 0)
        {
            var taken = (int) Math.Round(outcome.LifeChange * states.DamageTaken(target));
            if (states.Redirect(target) is { } guard)
            {
                var moved = (int) Math.Round(taken * guard.State.Redirect / 100.0);
                taken -= moved;

                // the guard's own states still count against what it takes for them (Big Brother takes half)
                Hurt(guard.Source, (int) Math.Round(moved * states.DamageTaken(guard.Source)));
            }

            outcome = outcome with { LifeChange = taken };
        }

        var stats = target.Stats;
        var before = stats.Life;
        var after = Math.Clamp(stats.Life - outcome.LifeChange, 0, stats.MaxLife);
        if (after <= 0 && before > 0 && states.CantFall(target)) after = 1;
        stats.Life = after;
        var change = before - stats.Life;

        // Threat: all the damage dealt, half of the healing actually done (overheal doesn't count), less for a healer whose
        // states quiet it. Hurting yourself (a carried poison whose enemy is gone) builds none
        if (attacker.Source != target || change < 0) attacker.Source.Threat += change > 0 ? change : -change * 0.5 * states.HealThreat(attacker.Source);

        // a heal shows green even when it restores nothing (the target was already full), a crit shows red on a hit and
        // blue on a heal
        if (outcome.LifeChange >= 0) battleHud.Popup(change.ToString(), Head(target), outcome.Critical ? HudPopupKind.Critical : HudPopupKind.Damage);
        else battleHud.Popup((-change).ToString(), Head(target), outcome.Critical ? HudPopupKind.CriticalHeal : HudPopupKind.Heal);

        if (from is { } source) AfterHit(arte, attacker, target, change, source);

        if (stats.Life <= 0 && !target.IsDown) Fall(target);

        // a state's tick (from is null) never counts: being poisoned doesn't stop anyone casting
        if (change > 0 && from is not null) TakeCastDamage(target, change);
    }

    // what a hit that landed does besides Life (never a state's tick): life steal, reflected damage, Mana, broken casts,
    // cooldowns and knock back
    private void AfterHit(Arte arte, AttackerSnapshot attacker, BattleFighter target, int change, Point from)
    {
        var user = attacker.Source;
        if (change > 0 && user != target)
        {
            var steal = arte.LifeSteal + states.LifeSteal(user);
            if (steal > 0 && !user.IsDown) Heal(user, (int) Math.Round(change * steal / 100.0));

            var reflect = states.Reflect(target);
            if (reflect > 0 && !user.IsDown) Hurt(user, (int) Math.Round(change * reflect / 100.0));

            states.EndOnDamage(target);
        }

        if (arte.ManaDamage != 0 && !target.IsDown)
        {
            var mana = target.Stats.Mana;
            target.Stats.Mana = Math.Clamp(mana - arte.ManaDamage, 0, target.Stats.MaxMana);
            var drained = mana - target.Stats.Mana;
            if (drained != 0) battleHud.Popup($"{(drained < 0 ? "+" : "-")}{Math.Abs(drained)} {gameDataService.GameSettings.ManaName}", Head(target), drained < 0 ? HudPopupKind.Heal : HudPopupKind.Damage);
        }

        if (arte.ManaGain != 0 && !user.IsDown) user.Stats.Mana = Math.Clamp(user.Stats.Mana + arte.ManaGain, 0, user.Stats.MaxMana);
        if (arte.BreaksCast && target.Casting is not null) BreakCast(target);

        if (arte.TargetCooldown > 0)
        {
            foreach (var slot in target.Slots.OfType<Arte>())
            {
                var left = target.Cooldowns.TryGetValue(slot.Guid, out var now) ? now.Left : 0;
                var targetCooldown = Cooldown(arte.TargetCooldown);
                if (left < targetCooldown) target.Cooldowns[slot.Guid] = (targetCooldown, targetCooldown);
            }
        }

        if (arte.KnockBack > 0 && !target.IsDown && !states.Unstoppable(target)) Push(target, from, arte.KnockBack);
    }

    // damage that isn't a hit (reflected, or taken for someone else): no roll, no Defense, but it can still fell or break a cast
    private void Hurt(BattleFighter fighter, int amount)
    {
        if (amount <= 0 || fighter.IsDown) return;

        var before = fighter.Stats.Life;
        var after = Math.Max(0, before - amount);
        if (after <= 0 && states.CantFall(fighter)) after = 1;
        fighter.Stats.Life = after;
        battleHud.Popup((before - after).ToString(), Head(fighter), HudPopupKind.Damage);
        states.EndOnDamage(fighter);
        if (fighter.Stats.Life <= 0) Fall(fighter);
        else TakeCastDamage(fighter, before - after);
    }

    private void Heal(BattleFighter fighter, int amount)
    {
        if (amount <= 0 || fighter.IsDown) return;

        var before = fighter.Stats.Life;
        fighter.Stats.Life = Math.Min(fighter.Stats.MaxLife, before + amount);
        battleHud.Popup((fighter.Stats.Life - before).ToString(), Head(fighter), HudPopupKind.Heal);
    }

    #endregion

    #region Moving fighters

    // the arte's move for its user: a dash forward slides, every other move is a leap that lands at once
    private void MoveUser(BattleFighter user, Arte arte)
    {
        var facing = Facing(user);
        var reach = (arte.MoveTiles + 0.5) * Tile;
        switch (arte.UserMove)
        {
            case ArteMove.Forward:
                StartSlide(user, facing, arte.MoveTiles);
                break;
            case ArteMove.Back:
                Leap(user, Opposite(facing), arte.MoveTiles);
                break;
            case ArteMove.ToTarget or ArteMove.BehindTarget:
            {
                var target = Fighters.Where(x => !x.IsDown && IsOpponent(user, x) && !states.CantBeTargeted(x) && Distance(Feet(user), Feet(x)) <= reach).MinBy(x => Distance(Feet(user), Feet(x)));
                if (target is null) return;

                // behind is the tile at its back, otherwise the tile on the user's side of it
                var side = arte.UserMove == ArteMove.BehindTarget ? Opposite(Facing(target)) : Toward(Feet(target), Feet(user));
                if (!LandBeside(user, target, side) && !LandBeside(user, target, Toward(Feet(target), Feet(user)))) return;

                Face(user, Toward(Feet(user), Feet(target)));
                break;
            }
            case ArteMove.ToAlly:
            {
                var ally = Fighters.Where(x => !x.IsDown && x != user && !IsOpponent(user, x) && Distance(Feet(user), Feet(x)) <= reach)
                    .MinBy(x => x.Stats.MaxLife <= 0 ? 1 : x.Stats.Life / (double) x.Stats.MaxLife);
                if (ally is not null) LandBeside(user, ally, Toward(Feet(ally), Feet(user)));
                break;
            }
        }
    }

    // puts the fighter on the tile next to the other one on that side, if it's free. True when it moved
    private bool LandBeside(BattleFighter fighter, BattleFighter beside, Direction side)
    {
        var (dx, dy) = Unit(side);
        var tile = FeetTile(beside.Body);
        var at = FeetTile(fighter.Body);
        return Shift(fighter.Body, tile.X + (dx * Tile) - at.X, tile.Y + (dy * Tile) - at.Y, side);
    }

    // a jump of up to so many tiles, a tile at a time, stopping short of whatever's in the way
    private void Leap(BattleFighter fighter, Direction way, int tiles)
    {
        var (dx, dy) = Unit(way);
        for (var i = 0; i < tiles; i++)
        {
            if (!Shift(fighter.Body, dx * Tile, dy * Tile, way)) return;
        }
    }

    // pushed away from where the hit came from: along whichever way it's farther from it
    private void Push(BattleFighter target, Point from, int tiles)
    {
        var at = FeetTile(target.Body);
        var (dx, dy) = (at.X - from.X, at.Y - from.Y);
        var way = Math.Abs(dx) < 1 && Math.Abs(dy) < 1 ? Opposite(Facing(target)) : Toward(from, at);
        StartSlide(target, way, tiles);
    }

    private void StartSlide(BattleFighter fighter, Direction way, int tiles)
    {
        if (tiles <= 0) return;

        _slides.RemoveAll(x => x.Fighter == fighter);
        _slides.Add(new Slide(fighter, way) { Left = tiles * Tile });
        Lock(fighter, true);
    }

    // the slides move a little each update until they've gone their distance or hit something
    private void UpdateSlides()
    {
        foreach (var slide in _slides.ToArray())
        {
            var (dx, dy) = Unit(slide.Way);
            var step = Math.Min(slide.Left, Tile * SlideTilesPerUpdate);
            slide.Left -= step;
            if (!slide.Fighter.IsDown && Shift(slide.Fighter.Body, dx * step, dy * step, slide.Way) && slide.Left > 0) continue;

            _slides.Remove(slide);
            if (!slide.Fighter.IsDown && slide.Fighter.Casting is null) Lock(slide.Fighter, false);
        }
    }

    // moves the body by so many scaled pixels when its hitboxes would be clear of walls and other fighters there
    private bool Shift(MapEntity body, double dx, double dy, Direction way)
    {
        if (body.GetModule<PositionModule>() is not { } position) return false;

        if (body.GetModule<EntityHitboxModule>() is { } hitboxModule)
        {
            var current = hitboxSystem.Project(hitboxModule, position, 0, 0);
            var moved = hitboxSystem.Project(hitboxModule, position, dx, dy);
            if (hitboxSystem.Collides(position, current, moved, way)) return false;
        }

        var movement = body.State<MovementState>();
        movement.DistanceX = 0;
        movement.DistanceY = 0;
        position.X += dx;
        position.Y += dy;
        return true;
    }

    private static (double X, double Y) Unit(Direction way) => way switch
    {
        Direction.Up => (0, -1),
        Direction.Left => (-1, 0),
        Direction.Right => (1, 0),
        _ => (0, 1)
    };

    private static Direction Opposite(Direction way) => way switch
    {
        Direction.Up => Direction.Down,
        Direction.Left => Direction.Right,
        Direction.Right => Direction.Left,
        _ => Direction.Up
    };

    // the way from one point to another, along whichever is farther
    private static Direction Toward(Point from, Point to)
    {
        var (dx, dy) = (to.X - from.X, to.Y - from.Y);
        if (Math.Abs(dx) > Math.Abs(dy)) return dx < 0 ? Direction.Left : Direction.Right;

        return dy < 0 ? Direction.Up : Direction.Down;
    }

    private static double Distance(Point a, Point b) => Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y)));

    // a hit still to come of an arte that lands more than once
    private sealed class PendingHit(Arte arte, AttackerSnapshot attacker, Point feet, double pushY, Direction facing)
    {
        public Arte Arte => arte;

        public AttackerSnapshot Attacker => attacker;

        public Point Feet => feet;

        public double PushY => pushY;

        public Direction Facing => facing;

        public int Left { get; set; }

        public int Wait { get; set; }
    }

    // a fighter dashing or knocked back: the way it goes and the scaled pixels still to go
    private sealed class Slide(BattleFighter fighter, Direction way)
    {
        public BattleFighter Fighter => fighter;

        public Direction Way => way;

        public double Left { get; set; }
    }

    #endregion

    #region Private Methods

    // damage from a hit that lowered a fighter's Life while they're casting adds up toward breaking the cast (Concentration).
    // Healing doesn't take anything off, a hit that did nothing adds nothing, and a fighter that fell has no cast left to break
    private void TakeCastDamage(BattleFighter target, int damage)
    {
        if (target.IsDown || target.Casting is null || damage <= 0) return;

        target.CastDamage += damage;
        if (target.CastDamage > attributes.Value(target, BattleAttributes.Concentration) * ConcentrationFactor) BreakCast(target);
    }

    // too much damage during a cast: it's over. The Mana was paid and the cooldown started when it began, and nothing
    // happens, the caster is just free again
    private void BreakCast(BattleFighter fighter)
    {
        fighter.Casting = null;
        fighter.CastLeft = 0;
        fighter.CastDamage = 0;
        Lock(fighter, false);
        PlayCastBrokenAnimation(fighter);
    }

    // TODO (user, 2026-11-25): the animation for a broken cast plays here, on the caster. It doesn't exist yet and a broken
    // cast has no other effect, popup or sound
    private void PlayCastBrokenAnimation(BattleFighter fighter)
    {
    }

    // the hit came from behind when its origin is on the back side of the target's feet tile: opposite the way it faces,
    // and farther back than it is to the side (so the back is a quarter-turn wide, the way the front is)
    private bool IsBehind(BattleFighter target, Point from)
    {
        var at = FeetTile(target.Body);
        var dx = from.X - at.X;
        var dy = from.Y - at.Y;

        return Facing(target) switch
        {
            Direction.Up => dy > 0 && dy >= Math.Abs(dx),
            Direction.Left => dx > 0 && dx >= Math.Abs(dy),
            Direction.Right => dx < 0 && -dx >= Math.Abs(dy),
            _ => dy < 0 && -dy >= Math.Abs(dx)
        };
    }

    private void ApplyStates(Arte arte, AttackerSnapshot attacker, BattleFighter target)
    {
        foreach (var id in arte.RemoveStates)
        {
            if (id == Incapacitated())
            {
                if (target.IsDown) GetUp(target);
            }
            else
            {
                states.Remove(target, id);
            }
        }

        if (arte.RemoveNegativeStates) states.RemoveNegative(target);
        if (arte.RemovePositiveStates) states.RemovePositive(target);

        // Random State puts on one of them, drawn for each target
        List<Guid> adding = arte.RandomState && arte.AddStates.Count > 1 ? [arte.AddStates[Random.Shared.Next(arte.AddStates.Count)]] : arte.AddStates;
        foreach (var id in adding) states.Add(target, id, attacker, arte.StateChances.GetValueOrDefault(id, 100));
    }

    // Incapacitated: every state goes and Incapacitated goes on, it can't move, nobody bumps into it, and enemies fade away.
    // Every projectile it fired disappears with it (a boss's meteor storm can't kill the party during the victory screen)
    private void Fall(BattleFighter fighter)
    {
        // nobody falls in an arte test: a dummy that would is back to full, so the arte can be tried again and again
        if (startService.ArteTest is not null)
        {
            fighter.Stats.Life = fighter.Stats.MaxLife;
            return;
        }

        fighter.IsDown = true;
        fighter.Casting = null;
        fighter.Threat = 0;
        states.Incapacitate(fighter, attributes.Snapshot(fighter));
        if (_battle is { } battle) states.SourceFell(battle.Fighters, fighter);
        foreach (var projectile in _projectiles.Where(x => !x.IsGone && x.Attacker.Source == fighter)) Remove(projectile);
        Lock(fighter, true);
        Solid(fighter, false);
        movementRouteSystem.FadeTo(fighter.Body, fighter.IsEnemy ? 0 : 0.4, 400);

        // an enemy leaves its money and drops where it fell, and they stay until someone picks them up or the battle ends
        if (fighter.IsEnemy) drops.Spawn(fighter.Stats, Feet(fighter), (int) (fighter.Body.GetModule<PositionModule>()?.SortZ ?? 0));
    }

    // a party member whose feet are over a pickup takes it: money goes to the party and an item into its bag
    private void Collect(ActiveBattle battle)
    {
        // a lost battle leaves everything on the floor
        if (_lost) return;

        var collectors = battle.Fighters.Where(x => !x.IsEnemy && !x.IsDown).ToArray();
        foreach (var (pickup, who) in drops.Update([.. collectors.Select(Feet)], Tile * 0.6))
        {
            if (pickup.ItemId is { } item)
            {
                partyService.ChangeItem(item, pickup.Amount);
                _rewards.AddItem(item, pickup.Name, pickup.Icon, pickup.Amount);
            }
            else
            {
                gameStateService.Money += pickup.Amount;
                _rewards.Money += pickup.Amount;
            }

            battleHud.Popup(pickup.ItemId is null ? $"+{pickup.Name}" : pickup.Name, Head(collectors[who]), HudPopupKind.Heal);
        }
    }

    private void GetUp(BattleFighter fighter)
    {
        fighter.IsDown = false;
        states.Remove(fighter, Incapacitated());
        Lock(fighter, false);
        Solid(fighter, true);
        movementRouteSystem.FadeTo(fighter.Body, 1, 200);
    }

    // holding Shift runs away (only in a battle that can be run from, and only while the leader is on their feet): a bar
    // fills over a few seconds and letting go empties it at once. When it's full the escape can still fail and the fight
    // carries on, and trying again costs nothing. A successful escape ends the battle with no EXP, no spoils and no
    // victory screen
    private void UpdateFlee(ActiveBattle battle)
    {
        var leader = battle.Fighters.FirstOrDefault(x => x.IsLeader);
        var holding = CanRun(battle) && !_won && !_lost && leader is { IsDown: false } && inputService.Shift;
        _fleeProgress = holding ? _fleeProgress + 1 : 0;
        battle.FleeFraction = Math.Min(1.0, _fleeProgress / (double) FleeUpdates);
        if (_fleeProgress < FleeUpdates || leader is null) return;

        _fleeProgress = 0;
        battle.FleeFraction = 0;
        if (Random.Shared.NextDouble() < FleeFailChance)
        {
            battleHud.Popup("Couldn't escape!", Head(leader), HudPopupKind.Miss);
            return;
        }

        battleHud.Popup("Escaped!", Head(leader), HudPopupKind.Heal);
        End(battle);
    }

    // running away is the troop's setting (Can Run on the Troops page), so it's the same wherever the fight starts from
    private static bool CanRun(ActiveBattle battle) => battle.Request.Troop.CanRun;

    // victory when every enemy is down, defeat when every party member is. The first one settled is final, and a win comes
    // first: if both sides fall in the same update the party won. A party that's lost stays lost even if the last enemy
    // then falls to something lingering (a poison it left behind), so defeat never shows Victory
    private void CheckForEnd(ActiveBattle battle)
    {
        var enemiesDown = battle.Fighters.Where(x => x.OriginalTeam == BattleFighter.EnemyTeam).All(x => x.IsDown);
        var partyDown = battle.Fighters.Where(x => x.OriginalTeam == BattleFighter.PartyTeam).All(x => x.IsDown);
        if (!_won && !_lost)
        {
            if (enemiesDown) Win(battle);
            else if (partyDown) Lose(battle);
        }

        if (_lost)
        {
            Defeat(battle);
            return;
        }

        if (!_won)
        {
            _endTimer = 0;
            return;
        }

        // a won battle waits out its whole pause, so the party can pick up what the enemies left and nothing cuts it short
        if (++_endTimer < _endWait) return;

        // then the Victory banner plays (anything still lying there is lost, so nothing is picked up under it), and the
        // victory screen opens the moment it's gone. The battle ends when that's closed
        if (!_bannerShown)
        {
            _bannerShown = true;
            gameStateService.IsFrozen = true;
            drops.Clear();
            animationSystem.PlayOnScreen(gameDataService.GameSettings.VictoryAnimation);
        }

        if (animationSystem.IsPlayingOnScreen) return;

        _summarized = true;
        victoryScreen.Show(_rewards);
    }

    // every party member on the field is down: the party lost. Nobody is left to pick anything up, so what the enemies
    // that fell dropped is lost, and no EXP or spoils are handed out. The Defeat banner plays only when the loss can end the
    // game: a scripted story loss (Can Lose) just carries on, so it isn't announced
    private void Lose(ActiveBattle battle)
    {
        _lost = true;
        _endTimer = 0;
        drops.Clear();
        if (!CanLose(battle)) animationSystem.PlayOnScreen(gameDataService.GameSettings.DefeatAnimation);
    }

    // after the same short pause a win has (and once the Defeat banner has finished), a battle that can't be lost for good
    // just ends and the story carries on (the fallen get up with 1 Life), and any other opens the game over screen. What
    // follows is settled when it's closed
    private void Defeat(ActiveBattle battle)
    {
        if (++_endTimer < EndDelay || animationSystem.IsPlayingOnScreen) return;

        if (CanLose(battle))
        {
            End(battle);
            return;
        }

        _gameOver = true;
        gameOverScreen.Show(gameDataService.GameSettings.Defeat);
    }

    // a scripted fight (a tutorial, a story loss) is a troop marked Can Lose (Troops page), and losing it is never a game
    // over, wherever the fight starts from
    private static bool CanLose(ActiveBattle battle) => battle.Request.Troop.CanLose;

    // the game over screen was closed. Retry puts the party, the money and the bag back the way they were when the fight
    // began and asks for the same fight again once the party is back on the story map. Game Over is the game over
    // sequence's business (it has nowhere to go yet, so it just returns the party to the story map)
    private void Settle(ActiveBattle battle)
    {
        if (gameDataService.GameSettings.Defeat != DefeatOutcome.Retry)
        {
            gameOverSequence.Play(() => End(battle));
            return;
        }

        End(battle);
        foreach (var (fighter, life, mana) in _startStats)
        {
            fighter.Stats.Life = life;
            fighter.Stats.Mana = mana;
        }

        gameStateService.Money = _startMoney;
        gameStateService.Items.Clear();
        foreach (var (id, count) in _startItems) gameStateService.Items[id] = count;
        partyStates.Restore(_startStates);

        battle.Retry = true;
    }

    // how the party stands as the fight begins, for a retry
    private void Remember(ActiveBattle battle)
    {
        _startStats.Clear();
        _startStats.AddRange(battle.Fighters.Where(x => !x.IsEnemy).Select(x => (x, x.Stats.Life, x.Stats.Mana)));
        _startMoney = gameStateService.Money;
        _startItems.Clear();
        foreach (var (id, count) in gameStateService.Items) _startItems[id] = count;
        _startStates = partyStates.Snapshot();
    }

    // the battle is officially won the moment the last enemy falls: everyone on the field is on their feet with every state
    // cleared, and EXP goes out in full to everyone in the party except the ones who were down right then. The party
    // members not in the fight get it too
    private void Win(ActiveBattle battle)
    {
        _won = true;
        mapAudio.FadeOutBgm(MusicFadeSeconds);
        _endWait = drops.Count > 0 ? PickupDelay : EndDelay;

        var experience = battle.Fighters.Where(x => x.OriginalTeam == BattleFighter.EnemyTeam).Sum(x => x.Stats.Experience);
        _rewards.Experience = experience;
        var fallen = battle.Fighters.Where(x => !x.IsEnemy && x.IsDown).Select(x => x.Stats).ToHashSet();
        foreach (var id in gameStateService.OwnedParty)
        {
            if (partyService.Actor(id) is not { } actor) continue;

            if (fallen.Contains(actor))
            {
                _rewards.Members.Add(new BattleRewards.Member(actor.Name, actor.FaceName, actor.FaceIndex, 0, actor.Level, actor.Level, true));
                continue;
            }

            var before = actor.Level;
            var levels = partyService.GainExperience(actor, experience);
            _rewards.Members.Add(new BattleRewards.Member(actor.Name, actor.FaceName, actor.FaceIndex, experience, before, actor.Level, false));
            if (battle.Fighters.FirstOrDefault(x => x.Stats == actor) is not { } onField) continue;

            if (experience > 0) battleHud.Popup($"+{experience} EXP", Head(onField), HudPopupKind.Heal);
            if (levels <= 0) continue;

            // the level-up recovery clears the states too, even the ones that would have remained after the battle
            onField.States.Clear();
            battleHud.Popup($"Level {actor.Level}!", Head(onField), HudPopupKind.Heal);
        }

        foreach (var fighter in battle.Fighters)
        {
            states.EndOfBattle(fighter);
            if (fighter.IsEnemy || !fighter.IsDown) continue;

            fighter.Stats.Life = 1;
            GetUp(fighter);
        }
    }

    // the battle officially ends: the fallen get up with 1 Life, and the party goes back to the story map
    private void End(ActiveBattle battle)
    {
        gameStateService.IsFrozen = false;
        foreach (var projectile in _projectiles) Remove(projectile);
        _projectiles.Clear();
        ClearSpent();
        _pendingHits.Clear();
        _slides.Clear();

        // whatever wasn't picked up is lost
        drops.Clear();

        foreach (var fighter in battle.Fighters) states.EndOfBattle(fighter);

        // what remains (and what's left of its clock) goes back with the party
        partyStates.CarryOut(battle.Fighters);

        foreach (var fighter in battle.Fighters.Where(x => !x.IsEnemy))
        {
            if (fighter.Stats.Life <= 0) fighter.Stats.Life = 1;
        }

        battle.IsEnding = true;
        gameStateService.EdgeTransfer = new EdgeTransfer(battle.ReturnMap, battle.ReturnX, battle.ReturnY, battle.ReturnDirection);
    }

    private static void Lock(BattleFighter fighter, bool locked) => fighter.Body.State<BattleLockState>().Locked = locked;

    // a fighter that's down can be walked through (its hitbox still counts for a revive)
    private static void Solid(BattleFighter fighter, bool solid)
    {
        foreach (var hitboxes in fighter.Body.Entity.Pages.SelectMany(x => x.Modules).OfType<EntityHitboxModule>()) hitboxes.Collide = solid;
    }

    // who an arte's scope lets it touch: teams are from the user's side (the team they were on when they used it, which
    // a projectile remembers), and a target is judged by its Original Team
    private static bool InScope(EffectScope scope, BattleFighter user, int team, BattleFighter target, bool revives)
    {
        var ally = target.OriginalTeam == team;
        if (target.IsDown && !revives) return false;

        return scope switch
        {
            EffectScope.Enemies => !ally,
            EffectScope.Allies => ally,
            EffectScope.Self => target == user,
            EffectScope.Party => ally,
            EffectScope.DeadAlly => ally && target.IsDown,
            EffectScope.DeadEnemy => !ally && target.IsDown,
            EffectScope.All or EffectScope.AllNotDead or EffectScope.AllDead => true,
            _ => false
        };
    }

    // Self and Party don't need the hitbox, everything else has to be inside one of them
    private bool Touches(BattleFighter target, Rect[] boxes, EffectScope scope)
    {
        if (scope is EffectScope.Self or EffectScope.Party) return true;
        if (hitboxSystem.Main(target.Body) is not { } body) return false;

        return boxes.Any(box => body.Collide(box.X, box.Y, box.Width, box.Height));
    }

    // the arte's hitboxes in scaled map pixels, drawn from the tile the origin stands on (the user, or a projectile where
    // it detonates). An arte that turns with its user uses the hitboxes drawn for the way they face, exactly as drawn. A
    // direction with none of its own turns the down hitboxes about the tile's middle instead, and facing up those are
    // measured from the top of the origin's hitbox, so an up swing touches the body instead of leaving a gap above it
    private IEnumerable<Rect> Hitboxes(MapEntity origin, Arte arte, Direction facing) => Hitboxes(FeetTile(origin), PushUp(origin, arte, facing), arte, facing);

    // facing up, the turned down hitboxes are measured from the top of the origin's hitbox instead of its feet tile
    private double PushUp(MapEntity origin, Arte arte, Direction facing)
    {
        var turn = arte.DirectionRotate ? facing : Direction.Down;
        if (turn != Direction.Up || arte.HitboxesFor(turn).Count > 0) return 0;

        return hitboxSystem.Main(origin) is { } body ? body.Y - FeetTile(origin).Y : 0.0;
    }

    private IEnumerable<Rect> Hitboxes(Point feet, double pushY, Arte arte, Direction facing)
    {
        var scale = gameDataService.ScaleFactor;
        var turn = arte.DirectionRotate ? facing : Direction.Down;

        var drawn = arte.HitboxesFor(turn);
        if (turn == Direction.Down || drawn.Count > 0)
        {
            foreach (var box in drawn) yield return new Rect(feet.X + (box.OffsetX * scale), feet.Y + (box.OffsetY * scale), box.Width * scale, box.Height * scale);
            yield break;
        }

        foreach (var box in arte.Hitboxes.Select(x => Arte.TurnedFromDown(x, turn, gameDataService.GridSize)))
        {
            yield return new Rect(feet.X + (box.OffsetX * scale), feet.Y + (box.OffsetY * scale) + pushY, box.Width * scale, box.Height * scale);
        }
    }

    // the top left of the tile the body stands on: under the middle of the sprite's bottom
    private Point FeetTile(MapEntity body)
    {
        var scale = gameDataService.ScaleFactor;
        var tile = gameDataService.GridSize * scale;
        var position = body.GetModule<PositionModule>();
        var sprite = body.State<CharacterImageState>().Sprite;
        var (width, height) = sprite is null ? (tile, tile) : (sprite.Width * scale, sprite.Height * scale);
        return new Point((position?.X ?? 0) + ((width - tile) / 2.0), (position?.Y ?? 0) + height - tile);
    }

    // just over the head, where a damage number starts
    private Point Head(BattleFighter fighter)
    {
        var sprite = fighter.Body.State<CharacterImageState>().Sprite;
        return sprite is null ? default : new Point(sprite.X + (sprite.Width * gameDataService.ScaleFactor / 2.0), sprite.Y);
    }

    private static Direction Facing(BattleFighter fighter) => Facing(fighter.Body);

    private static Direction Facing(MapEntity body)
    {
        return body.GetModule<PositionModule>() is { } position ? (Direction) (Math.Max(0, (int) position.Direction) % 4) : Direction.Down;
    }

    // the arte's go-off animation on what it goes off from (its user, or the projectile it goes off on), turned the way
    // that faces like the arte: one animation moved and turned for the way it faces, or the animation for that way
    // picked by Id
    private PlayingAnimation? PlayArteAnimation(MapEntity body, Arte arte, Guid? animation)
    {
        var facing = Facing(body);
        return MovesAndRotates(arte)
            ? animationSystem.Play(body, animation, arte.AnimationFor(facing))
            : animationSystem.Play(body, Turned(arte, animation, facing));
    }

    private static bool MovesAndRotates(Arte arte) => arte is { DirectionRotate: true, DirectionAnimations: DirectionAnimations.MoveAndRotate };

    // "Rotate Arte With Character Direction" picks the animation for the way the user faces by animation Id: the arte's
    // own animation facing down, Id + 1 facing left, + 2 facing right and + 3 facing up. By Id, not by place in the
    // Animations list, which is loaded in file order. When there's no animation with that Id, the arte's own one plays
    private Guid? Turned(Arte arte, Guid? animationId, Direction facing)
    {
        if (!arte.DirectionRotate || MovesAndRotates(arte) || gameDataService.Animations.ById(animationId) is not { } animation) return animationId;

        var turnedId = animation.Id + (int) facing;
        return gameDataService.Animations.FirstOrDefault(x => x.Id == turnedId)?.Guid ?? animationId;
    }

    private Guid Incapacitated() => states.IncapacitatedId;

    #endregion
}
