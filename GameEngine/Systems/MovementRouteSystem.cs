using Windows.Foundation;
using GameEngine.Models;
using GameEngine.Models.Battle;
using GameEngine.Navigation;
using GameEngine.Pages;
using GameEngine.Services.GameState;
using GameLibrary.Enumerations;
using GameLibrary.Models.Actions;
using GameLibrary.Models.Modules;
using GameLibrary.Models.Movements;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Media;

namespace GameEngine.Systems;

/// <summary>
/// Walks entities through their movement routes one step at a time. A move is a tile, waits are in milliseconds.
/// A blocked step waits until the way is clear, or is skipped when the route skips what it can't do.
/// Move toward and move away find their way with the navigation service and search again as they go.
/// Detonate, Hit, Activate Arte and Activate Random Arte only mean something to an arte projectile in a battle: the step
/// is noted on the projectile's state for the battle runner (Detonate also ends the route), and on every other entity
/// it's skipped. Move Toward Fighter is projectile-only too: the battle picks the fighter and the projectile walks to them.
/// Place Randomly puts the entity on a random open tile of the area it stands in, and Play Animation can hold the route
/// until the animation ends.
/// </summary>
public class MovementRouteSystem(
    IGameDataService gameDataService,
    IGameStateService gameStateService,
    IAudioService audioService,
    NavigationService navigationService,
    PathWalker pathWalker,
    HitboxSystem hitboxSystem,
    BalloonSystem balloonSystem,
    AnimationSystem animationSystem) : IEntitySystem
{
    #region Constants

    private static readonly Direction[] Directions = [Direction.Up, Direction.Down, Direction.Left, Direction.Right];

    #endregion

    #region Fields

    private readonly Random _random = new();

    #endregion

    #region Properties

    private double Tile => gameDataService.GridSize * gameDataService.ScaleFactor;

    // one walking step (the grid divided by Division), the unit a move step's Steps count is in
    private double StepPixels => gameDataService.StepSize * gameDataService.ScaleFactor;

    #endregion

    #region Methods

    // puts the entity on the route from its first step, any route it was on stops
    public void Start(MapEntity entity, EntityMovementAction route)
    {
        var state = entity.State<RouteState>();
        state.Route = route;
        state.Index = 0;
        state.StepStarted = false;
        state.Walk.Reset();
    }

    // whether the entity is still on the route, a repeating route never finishes
    public bool IsFollowing(MapEntity entity, EntityMovementAction route) => !entity.IsErased && entity.State<RouteState>().Route == route;

    public void Update(MapEntity entity)
    {
        UpdateAppearance(entity);

        var state = entity.State<RouteState>();
        if (state.Route is not { } route || entity.GetModule<PositionModule>() is not { } position) return;

        // instant steps run one after another, a step that takes time holds the route
        for (var count = 0; count < route.Route.Count + 1; count++)
        {
            if (state.Index >= route.Route.Count)
            {
                if (!route.Repeat || route.Route.Count == 0)
                {
                    state.Route = null;
                    return;
                }

                state.Index = 0;
            }

            var movement = route.Route[state.Index];
            var target = Target(entity, movement);
            var result = target?.GetModule<PositionModule>() is { } targetPosition ? Run(target, targetPosition, state, movement, entity) : StepResult.Done;

            if (result == StepResult.Busy) return;
            if (result == StepResult.End)
            {
                state.Route = null;
                return;
            }

            if (result == StepResult.Blocked && !route.SkipIfInterrupted) return;

            state.Index++;
            state.StepStarted = false;
            state.Walk.Reset();
        }
    }

    #endregion

    #region Steps

    // entity is who the step moves, owner is the entity whose route it is
    private StepResult Run(MapEntity entity, PositionModule position, RouteState state, Movement movement, MapEntity owner)
    {
        switch (movement)
        {
            case MoveMovement { Random: false } move:
                return Result(pathWalker.Walk(entity, position, state.Walk, move.Direction, move.Steps * StepPixels));

            // a random way is picked once for the step, and one that's blocked is just skipped
            case MoveMovement randomMove:
                if (!state.StepStarted)
                {
                    state.StepStarted = true;
                    state.Way = Directions[_random.Next(Directions.Length)];
                }

                var random = Result(pathWalker.Walk(entity, position, state.Walk, state.Way, randomMove.Steps * StepPixels));
                return random == StepResult.Blocked ? StepResult.Done : random;

            case StepForwardMovement forward:
                return Result(pathWalker.Walk(entity, position, state.Walk, position.Direction, forward.Steps * StepPixels));

            // backward keeps facing the same way
            case StepAwayMovement backward:
                return Result(pathWalker.Walk(entity, position, state.Walk, Opposite(position.Direction), backward.Steps * StepPixels, true));

            // someone that can't be got to keeps being tried, running away is done once it can't get any farther
            case MoveTowardMovement { TargetType: MovementTarget.ThisEntity }:
                return LineUp(entity, position, state, owner);

            case MoveTowardMovement { TargetType: MovementTarget.Location } spot:
                var origin = spot.FromSelf && owner.GetModule<PositionModule>() is { } ownerPosition ? new Point(ownerPosition.X, ownerPosition.Y) : new Point(0, 0);
                var scale = gameDataService.ScaleFactor;
                return ToSpot(entity, position, state, new Point(origin.X + (spot.TargetX * scale), origin.Y + (spot.TargetY * scale)));

            case MoveTowardMovement toward:
                return TowardGoal(entity, toward) is { } towardGoal ? Result(pathWalker.Follow(entity, position, state.Walk, towardGoal)) : StepResult.Done;

            case MoveAwayMovement away:
                if (AwayGoal(away, owner) is not { } awayGoal) return StepResult.Done;
                var fled = pathWalker.Follow(entity, position, state.Walk, awayGoal);
                return fled == WalkResult.Stuck ? StepResult.Done : Result(fled);

            // a random wait picks its length once, when the step starts
            case WaitMovement wait:
                return Wait(state, wait.Random && !state.StepStarted ? _random.Next(wait.Wait, Math.Max(wait.Wait, wait.MaxWait) + 1) : wait.Wait);

            case PlaceRandomlyMovement:
                PlaceRandomly(entity, position, state);
                return StepResult.Done;

            // waiting holds the route until the animation has played through (an animation that doesn't exist never holds it)
            case AnimationMovement animation:
                if (!state.StepStarted)
                {
                    state.StepStarted = true;
                    animationSystem.Play(entity, animation.AnimationId);
                }

                return animation.WaitForCompletion && animationSystem.IsPlaying(entity) ? StepResult.Busy : StepResult.Done;

            case TurnMovement turn:
                Turn(entity, position, turn.Random ? Directions[_random.Next(Directions.Length)] : turn.Direction);
                return StepResult.Done;

            case Turn180Movement:
                Turn(entity, position, Opposite(position.Direction));
                return StepResult.Done;

            case TurnTowardEntityMovement toward:
                if (Other(toward.TargetPlayer, toward.TargetEntityId) is { } towardOther) Turn(entity, position, Facing(entity, position, towardOther));
                return StepResult.Done;

            case TurnAwayEntityMovement away:
                if (Other(away.TargetPlayer, away.TargetEntityId) is { } awayOther) Turn(entity, position, Opposite(Facing(entity, position, awayOther)));
                return StepResult.Done;

            case SpeedMovement speed:
                if (entity.GetModule<MovementModule>() is { } speedModule) speedModule.Speed = speed.Speed;
                return StepResult.Done;

            case DirectionFixMovement fix:
                if (entity.GetModule<MovementModule>() is { } fixModule) fixModule.FixDirection = !fix.Disabled;
                return StepResult.Done;

            // through on walks through everything
            case ThroughMovement through:
                if (entity.GetModule<EntityHitboxModule>() is { } hitboxModule) hitboxModule.Collide = through.Disabled;
                return StepResult.Done;

            // the stepping animation keeps the feet going while standing
            case SteppingMovement stepping:
                if (entity.GetModule<MovementModule>() is { } steppingModule) steppingModule.AutoStepping = !stepping.Disabled;
                return StepResult.Done;

            // the fade holds the route until it's done, so a transfer after it doesn't cut it short
            case OpacityMovement opacity:
                var appearance = entity.State<AppearanceState>();
                if (!state.StepStarted)
                {
                    state.StepStarted = true;
                    FadeTo(entity, opacity.Opacity, opacity.TranslateTime);
                    if (opacity.TranslateTime <= 0) appearance.Opacity = appearance.TargetOpacity;
                }

                return appearance.Opacity == appearance.TargetOpacity ? StepResult.Done : StepResult.Busy;

            case BlendModeMovement blend:
                entity.State<AppearanceState>().BlendMode = blend.BlendMode;
                return StepResult.Done;

            case CharacterImageMovement image:
                if (entity.GetModule<CharacterImageModule>() is { } imageModule)
                {
                    imageModule.ImageName = image.CharacterName;
                    imageModule.Index = image.CharacterIndex;
                    position.Direction = image.Direction;
                }

                return StepResult.Done;

            // waiting holds the route until the balloon has played through and gone
            case BalloonMovement balloon:
                if (!state.StepStarted)
                {
                    state.StepStarted = true;
                    balloonSystem.Show(entity, balloon.BalloonIconId);
                }

                return balloon.WaitForCompletion && balloonSystem.IsShowing(entity) ? StepResult.Busy : StepResult.Done;

            case FlowMovement flow:
                Flow(entity, flow);
                return StepResult.Done;

            case PlayMediaMovement media:
                if (!string.IsNullOrEmpty(media.MediaName)) audioService.PlaySfx(media.MediaName, media.Volume, media.Pitch);
                return StepResult.Done;

            // a projectile goes off here and its route is over, the battle runner removes it
            case DetonateMovement when entity.State<ProjectileState>() is { IsProjectile: true } projectile:
                projectile.Detonated = true;
                return StepResult.End;

            // the arte goes off where the projectile is, and the projectile keeps going
            case ActivateArteMovement { ArteId: { } arteId } when entity.State<ProjectileState>() is { IsProjectile: true } projectile:
                projectile.Landings.Enqueue(arteId);
                return StepResult.Done;

            // one of the artes, drawn now, goes off where the projectile is
            case ActivateRandomArteMovement { ArteIds.Count: > 0 } draw when entity.State<ProjectileState>() is { IsProjectile: true } projectile:
                projectile.Landings.Enqueue(draw.ArteIds[_random.Next(draw.ArteIds.Count)]);
                return StepResult.Done;

            // the projectile's own arte lands where it is, and it keeps going
            case HitMovement when entity.State<ProjectileState>() is { IsProjectile: true } projectile:
                projectile.Landings.Enqueue(null);
                return StepResult.Done;

            case MoveTowardFighterMovement toward when entity.State<ProjectileState>() is { IsProjectile: true, Targets: { } targets } projectile:
                return TowardFighter(entity, position, state, toward, projectile, targets);

            default:
                return StepResult.Done;
        }
    }

    // the player, the picked entity, or the entity the route belongs to
    private MapEntity? Target(MapEntity entity, Movement movement)
    {
        if (movement.TargetsPlayer && movement.HasEntityTarget) return gameStateService.Player;
        if (movement.EntityId is { } guid && movement.HasEntityTarget) return gameStateService.MapEntities.FirstOrDefault(x => x.Entity.Guid == guid);
        return entity;
    }

    // a stuck walker is blocked as far as the route goes: it keeps trying, or skips the step
    private static StepResult Result(WalkResult result) => result switch
    {
        WalkResult.Done => StepResult.Done,
        WalkResult.Busy => StepResult.Busy,
        _ => StepResult.Blocked
    };

    private StepResult Wait(RouteState state, int milliseconds)
    {
        if (!state.StepStarted)
        {
            state.StepStarted = true;
            state.WaitUpdates = gameDataService.Updates(milliseconds);
        }

        return state.WaitUpdates-- > 0 ? StepResult.Busy : StepResult.Done;
    }

    // the nearest fighter the battle lets it go for, picked when the step starts (and again if they fall on the way),
    // followed until the projectile touches them. With nobody left to go for the projectile goes away
    private StepResult TowardFighter(MapEntity entity, PositionModule position, RouteState state, MoveTowardFighterMovement toward, ProjectileState projectile, IProjectileTargets targets)
    {
        var chased = projectile.Chasing;
        if (!state.StepStarted || chased is null || !targets.IsStanding(chased))
        {
            state.StepStarted = true;
            chased = targets.Nearest(entity, toward);
            projectile.Chasing = chased;
            if (chased is null)
            {
                projectile.Fizzled = true;
                return StepResult.End;
            }

            projectile.Touched.Add(chased);
        }

        var boxes = HitboxesOf(chased);
        if (boxes.Length == 0 || chased.GetModule<PositionModule>() is not { } chasedPosition) return StepResult.Done;

        // touching: its feet overlap one of their hitboxes
        var walked = pathWalker.Follow(entity, position, state.Walk, new NextToGoal(boxes, HitboxSystem.Level(chasedPosition), 0));
        if (walked is WalkResult.Done or WalkResult.Stuck) projectile.Chasing = null;
        return walked == WalkResult.Stuck ? StepResult.Done : Result(walked);
    }

    #endregion

    #region Goals

    // a spot in map pixels: the top left of its feet (its first hitbox, the tile under its picture when it has none)
    // lands exactly there. A path gets it within a nav cell, then it walks the last few pixels straight, across
    // first and then up or down. The spot is in scaled map pixels
    private StepResult ToSpot(MapEntity entity, PositionModule position, RouteState state, Point spot)
    {
        var walk = state.Walk;
        if (!state.StepStarted)
        {
            state.StepStarted = true;
            state.UpDownFirst = false;
            state.OrderSwaps = 0;
        }

        // a leg under way (a path cell or a straight walk) finishes first; a blocked one tries the other order
        if (walk.Started)
        {
            var leg = pathWalker.Walk(entity, position, walk, walk.Way, 0);
            if (leg == WalkResult.Blocked) return SwapOrder(state);
            if (leg != WalkResult.Done) return Result(leg);
        }

        var boxes = HitboxesOf(entity);
        var feet = boxes is [var first, ..] ? new Point(first.X, first.Y) : FeetTile(entity, position);
        var dx = spot.X - feet.X;
        var dy = spot.Y - feet.Y;
        if (Math.Abs(dx) < 0.5 && Math.Abs(dy) < 0.5) return StepResult.Done;

        var near = navigationService.CellPixels;
        if ((Math.Abs(dx) > near || Math.Abs(dy) > near) && boxes is [var box, ..])
        {
            var goal = new CenterGoal(box.X + (box.Width / 2.0) + dx, box.Y + (box.Height / 2.0) + dy, near);
            var followed = pathWalker.Follow(entity, position, walk, goal);
            if (followed != WalkResult.Stuck) return followed == WalkResult.Done ? StepResult.Busy : Result(followed);

            // the path search can't get it closer (a gap only just its width): it walks straight there instead
            walk.Reset();
        }

        var across = state.UpDownFirst ? Math.Abs(dy) < 0.5 : Math.Abs(dx) >= 0.5;
        var way = across ? (dx > 0 ? Direction.Right : Direction.Left) : (dy > 0 ? Direction.Down : Direction.Up);
        var straight = pathWalker.Walk(entity, position, walk, way, Math.Abs(across ? dx : dy));
        return straight == WalkResult.Blocked ? SwapOrder(state) : StepResult.Busy;
    }

    // Move Toward This Entity: the walker's feet go just outside the owner's first hitbox on the side it came from (the
    // way it faced when the step started), lined up with it, and it faces the owner. A step forward then takes it in,
    // whichever way the door or stairs are entered
    private StepResult LineUp(MapEntity entity, PositionModule position, RouteState state, MapEntity owner)
    {
        if (owner == entity || HitboxesOf(entity) is not [var feet, ..] || HitboxesOf(owner) is not [var box, ..]) return StepResult.Done;

        if (!state.StepStarted) state.Way = (Direction) (Math.Max(0, (int) position.Direction) % 4);

        var way = state.Way;
        var middleX = box.X + ((box.Width - feet.Width) / 2.0);
        var middleY = box.Y + ((box.Height - feet.Height) / 2.0);
        var spot = way switch
        {
            Direction.Down => new Point(middleX, box.Y - feet.Height),
            Direction.Left => new Point(box.X + box.Width, middleY),
            Direction.Right => new Point(box.X - feet.Width, middleY),
            _ => new Point(middleX, box.Y + box.Height)
        };

        var result = ToSpot(entity, position, state, spot);
        if (result == StepResult.Done) position.Direction = (Direction) (((int) position.Direction / 4 * 4) + (int) way);
        return result;
    }

    // blocked walking the last pixels: try them the other way round (up/down first or across first), and only after a
    // few swaps that both fail is the step blocked
    private static StepResult SwapOrder(RouteState state)
    {
        state.Walk.Reset();
        if (++state.OrderSwaps > 4) return StepResult.Blocked;

        state.UpDownFirst = !state.UpDownFirst;
        return StepResult.Busy;
    }

    // next to the player or an entity (by its id on the map)
    private NavGoal? TowardGoal(MapEntity walker, MoveTowardMovement toward)
    {
        if (Other(toward.TargetType == MovementTarget.Player, toward.TargetEntityId) is not { } other || other == walker) return null;

        var boxes = HitboxesOf(other);
        if (boxes.Length == 0 || other.GetModule<PositionModule>() is not { } position) return null;
        return new NextToGoal(boxes, HitboxSystem.Level(position), navigationService.CellPixels);
    }

    // a distance in tiles from the player, an entity, the route's own entity or a pixel of the map
    private NavGoal? AwayGoal(MoveAwayMovement away, MapEntity owner)
    {
        var distance = Math.Max(1, away.Distance) * Tile;
        if (away.TargetType == MovementTarget.Location) return new AwayGoal(away.TargetX * gameDataService.ScaleFactor, away.TargetY * gameDataService.ScaleFactor, distance);
        var other = away.TargetType == MovementTarget.ThisEntity ? owner : Other(away.TargetType == MovementTarget.Player, away.TargetEntityId);
        if (other is null) return null;

        var boxes = HitboxesOf(other);
        if (boxes.Length == 0) return null;
        return new AwayGoal(boxes[0].X + (boxes[0].Width / 2.0), boxes[0].Y + (boxes[0].Height / 2.0), distance);
    }

    private MapHitbox[] HitboxesOf(MapEntity entity)
    {
        if (entity.GetModule<EntityHitboxModule>() is not { } hitboxModule || entity.GetModule<PositionModule>() is not { } position) return [];
        var state = entity.State<HitboxState>();
        return HitboxSystem.Areas(hitboxModule, position.Direction).Select(state.Get).ToArray();
    }

    #endregion

    #region Place Randomly

    // the entity's feet go on a random open tile of the area it stands in: every tile it could reach from its own
    // without crossing a collision area on its level (the walls of a battle field). A tile another entity was placed on
    // is skipped while there are free ones. The whole entity moves with its feet, so its picture stands on the tile
    private void PlaceRandomly(MapEntity entity, PositionModule position, RouteState state)
    {
        if (gameStateService.ActiveMap is not { } map) return;

        var tile = Tile;
        var feet = FeetTile(entity, position);
        var start = ((int) Math.Floor((feet.X + (tile / 2.0)) / tile), (int) Math.Floor((feet.Y + (tile / 2.0)) / tile));
        var open = OpenArea(map.Width, map.Height, start, HitboxSystem.Level(position));
        if (open.Count == 0) return;

        var taken = gameStateService.MapEntities
            .Where(x => x != entity && !x.IsErased)
            .Select(x => x.State<RouteState>().PlacedTile)
            .OfType<(int X, int Y)>()
            .ToHashSet();
        var free = open.Where(x => !taken.Contains(x)).ToArray();
        var pick = free.Length > 0 ? free[_random.Next(free.Length)] : open[_random.Next(open.Count)];

        position.X += (pick.X * tile) - feet.X;
        position.Y += (pick.Y * tile) - feet.Y;
        state.PlacedTile = pick;
        state.Walk.Reset();

        // a projectile jumped, so its contact check doesn't sweep across everything between where it was and here
        if (entity.State<ProjectileState>() is { IsProjectile: true } projectile) projectile.Jumped = true;
    }

    // the tiles reachable from the start tile, walking tile to tile, without stepping on a collision area of the level
    private List<(int X, int Y)> OpenArea(int width, int height, (int X, int Y) start, int level)
    {
        var scale = gameDataService.ScaleFactor;
        var tile = Tile;
        var walls = gameStateService.MapAreas
            .Where(x => x.AreaType == MapAreaType.Collision && x.Level == level)
            .Select(x => (X: x.OffsetX * scale, Y: x.OffsetY * scale, Width: x.Width * scale, Height: x.Height * scale))
            .ToArray();

        var open = new List<(int X, int Y)>();
        var seen = new HashSet<(int X, int Y)> { start };
        var waiting = new Queue<(int X, int Y)>([start]);
        while (waiting.TryDequeue(out var cell))
        {
            if (cell.X < 0 || cell.Y < 0 || cell.X >= width || cell.Y >= height) continue;

            var (x, y) = (cell.X * tile, cell.Y * tile);
            if (walls.Any(wall => wall.X < x + tile && x < wall.X + wall.Width && wall.Y < y + tile && y < wall.Y + wall.Height)) continue;

            open.Add(cell);
            foreach (var next in new[] { (cell.X + 1, cell.Y), (cell.X - 1, cell.Y), (cell.X, cell.Y + 1), (cell.X, cell.Y - 1) })
            {
                if (seen.Add(next)) waiting.Enqueue(next);
            }
        }

        return open;
    }

    // the top left of the tile the entity stands on: under the middle of the bottom of its picture
    private Point FeetTile(MapEntity entity, PositionModule position)
    {
        var scale = gameDataService.ScaleFactor;
        var tile = Tile;
        var sprite = entity.State<CharacterImageState>().Sprite;
        var (width, height) = sprite is null ? (tile, tile) : (sprite.Width * scale, sprite.Height * scale);
        return new Point(position.X + ((width - tile) / 2.0), position.Y + height - tile);
    }

    #endregion

    #region Private Methods

    // the player, or an entity by its id on the map
    private MapEntity? Other(bool player, int? id)
    {
        if (player) return gameStateService.Player;
        return id is { } mapId ? gameStateService.MapEntities.FirstOrDefault(x => x.Entity.Id == mapId) : null;
    }

    private static void Turn(MapEntity entity, PositionModule position, Direction direction)
    {
        if (entity.GetModule<MovementModule>() is { FixDirection: true }) return;
        position.Direction = direction;
    }

    // the way from the entity to the other by where their feet are, the way it already faces on the same spot
    private Direction Facing(MapEntity entity, PositionModule position, MapEntity other)
    {
        return hitboxSystem.Toward(entity, other) is var way and not Direction.None ? way : position.Direction;
    }

    // fades the entity to the opacity over the time, the update steps it along
    public void FadeTo(MapEntity entity, double opacity, int milliseconds)
    {
        var appearance = entity.State<AppearanceState>();
        var updates = Math.Max(1, gameDataService.Updates(milliseconds));
        appearance.TargetOpacity = Math.Clamp(opacity, 0, 1);
        appearance.OpacityPerUpdate = Math.Abs(appearance.TargetOpacity - appearance.Opacity) / updates;
    }

    private static void UpdateAppearance(MapEntity entity)
    {
        var appearance = entity.State<AppearanceState>();
        appearance.Tint.Step();
        if (appearance.Opacity == appearance.TargetOpacity) return;

        var step = Math.Max(appearance.OpacityPerUpdate, 0.0001);
        appearance.Opacity = appearance.Opacity < appearance.TargetOpacity
            ? Math.Min(appearance.TargetOpacity, appearance.Opacity + step)
            : Math.Max(appearance.TargetOpacity, appearance.Opacity - step);
    }

    // switches, variables and self switches, like control flow on a page
    private void Flow(MapEntity entity, FlowMovement flow)
    {
        if (!string.IsNullOrEmpty(flow.SwitchName) && flow.SwitchValue is { } switchValue) gameStateService.Switches[flow.SwitchName] = switchValue;
        if (!string.IsNullOrEmpty(flow.VariableName)) gameStateService.Variables[flow.VariableName] = flow.VariableValue ?? string.Empty;
        if (flow.SelfSwitchKey is { } key && bool.TryParse(flow.SelfSwitchValue, out var selfValue))
        {
            var owner = flow.SelfSwitchEntity is { } id ? gameStateService.MapEntities.FirstOrDefault(x => x.Entity.Id == id) : entity;
            if (owner is not null) gameStateService.SetSelfSwitch(owner, key, selfValue);
        }
    }

    private static Direction Opposite(Direction direction) => direction switch
    {
        Direction.Up => Direction.Down,
        Direction.Down => Direction.Up,
        Direction.Left => Direction.Right,
        Direction.Right => Direction.Left,
        _ => direction
    };

    #endregion

    #region Types

    private enum StepResult
    {
        Done,
        Busy,
        Blocked,

        // the route stops here (a projectile detonated)
        End
    }

    #endregion
}
