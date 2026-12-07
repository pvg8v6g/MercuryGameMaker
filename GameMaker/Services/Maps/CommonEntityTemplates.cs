using GameLibrary.Enumerations;
using GameLibrary.Models;
using GameLibrary.Models.Actions;
using GameLibrary.Models.Areas;
using GameLibrary.Models.Modules;
using GameLibrary.Models.Movements;
using Page = GameLibrary.Models.Page;

namespace GameMaker.Services.Maps;

/// <summary>
/// The common entities every game has without saving any: a door, stairs and a chest, set up the RPG Maker way. Their picture
/// is a '$' character sheet whose four direction rows are the four frames of opening (Down closed, Left, Right, Up
/// open), so opening is the entity turning Left, Right, Up. Their direction is fixed so talking to them never turns them,
/// the opening route unfixes it, turns, and fixes it again. Everything sits in a branch on the player facing Up, so
/// bumping it from the side does nothing. Pick the sheet (and for a door or stairs where they lead) after placing.
/// Going through a door or up the stairs: the player walks to the exact spot (counted from the entity, so it works
/// wherever it's put), faces in, the door opens, the player walks in with Through on and fades out, the transfer runs,
/// and on the new map Through goes off and the player shows again.
/// </summary>
public static class CommonEntityTemplates
{
    #region Methods

    // fresh copies each time, so the menu's ones are never changed by a placed entity
    public static IEnumerable<Entity> BuiltIn() => [Door(), Stairs(), Chest()];

    // walk into it: it swings open and the player goes through. A door picture is a tile wide and two tall, the bottom
    // tile is the doorway that's walked into. The player lines up below the doorway and walks half a tile in. Only
    // from below (a door on a north wall): for a south door change the branch to Down
    public static Entity Door()
    {
        var route = Approach();
        foreach (var step in OpenRoute().Route) route.Route.Add(step);
        GoIn(route);
        var transfer = new EntityTransferAction { TargetsPlayer = true, Direction = Direction.Up };
        return Make("Door", PageTrigger.PlayerTouch, new Area { OffsetX = 0, OffsetY = 48, Width = 48, Height = 48 }, FacingUp(route, transfer, Arrived()));
    }

    // walk onto them from any side: the player lines up next to the stairs' tile on the side they came from and steps
    // in. No picture (the stairs are part of the ground) and nothing solid, so it's the tile that's stepped on
    public static Entity Stairs()
    {
        var route = Approach();
        GoIn(route);
        var transfer = new EntityTransferAction { TargetsPlayer = true, Direction = Direction.Down };
        var stairs = Make("Stairs", PageTrigger.PlayerTouch, new Area { OffsetX = 0, OffsetY = 0, Width = 48, Height = 48 }, route, transfer, Arrived());
        stairs.Pages[0].Modules.OfType<EntityHitboxModule>().First().Collide = false;
        return stairs;
    }

    // use it: the lid opens. A chest picture is a tile, its body the bottom part of it
    public static Entity Chest()
    {
        return Make("Chest", PageTrigger.Action, new Area { OffsetX = 4, OffsetY = 20, Width = 40, Height = 26 }, FacingUp(OpenRoute()));
    }

    // the four frames of opening: direction fix off, Left, Right, Up a beat apart, direction fix on again
    public static EntityMovementAction OpenRoute()
    {
        var route = new EntityMovementAction { WaitForCompletion = true };
        route.Route.Add(new DirectionFixMovement { Disabled = true });
        foreach (var direction in new[] { Direction.Left, Direction.Right, Direction.Up })
        {
            route.Route.Add(new TurnMovement { Direction = direction });
            route.Route.Add(new WaitMovement { Wait = 90 });
        }

        route.Route.Add(new DirectionFixMovement { Disabled = false });
        return route;
    }

    // the player lines up next to the entity on the side they came from and faces it (Move Toward This Entity); the
    // step forward after it takes them in, whichever way that is
    public static EntityMovementAction Approach()
    {
        var route = new EntityMovementAction { WaitForCompletion = true };
        route.Route.Add(Player(new MoveTowardMovement { TargetType = MovementTarget.ThisEntity }));
        return route;
    }

    // the player walks half a tile in (6 character steps of 4 px on a 48 grid) and fades out before the transfer
    public static void GoIn(EntityMovementAction route)
    {
        route.Route.Add(Player(new ThroughMovement()));
        route.Route.Add(Player(new StepForwardMovement { Steps = 6 }));
        route.Route.Add(Player(new OpacityMovement { Opacity = 0, TranslateTime = 250 }));
    }

    // on the new map: solid again and shown
    public static EntityMovementAction Arrived()
    {
        var route = new EntityMovementAction { WaitForCompletion = false };
        route.Route.Add(Player(new ThroughMovement { Disabled = true }));
        route.Route.Add(Player(new OpacityMovement { Opacity = 1, TranslateTime = 0 }));
        return route;
    }

    // the actions run only when the player faces Up, into a door or chest on the wall above them
    public static BranchAction FacingUp(params PageAction[] actions)
    {
        var branch = new BranchAction
        {
            ConditionType = BranchConditionType.EntityDirection,
            EntityDirectionConditionPlayer = true,
            EntityDirectionConditionDirection = Direction.Up
        };
        foreach (var action in actions) branch.BranchActions.Add(action);
        return branch;
    }

    #endregion

    #region Private Methods

    private static Movement Player(Movement movement)
    {
        movement.TargetsPlayer = true;
        movement.TargetName = "Player";
        return movement;
    }

    private static Entity Make(string name, PageTrigger trigger, Area hitbox, params PageAction[] actions)
    {
        var entity = new Entity { Name = name };
        var page = new Page { Id = 1, Name = "Page 1", EntityId = entity.Guid, PageTrigger = trigger };
        page.Modules.Add(new PositionModule());
        page.Modules.Add(new CharacterImageModule());
        var hitboxes = new EntityHitboxModule { Collide = true };
        hitboxes.Hitboxes[Direction.None] = [hitbox];
        page.Modules.Add(hitboxes);
        page.Modules.Add(new MovementModule { Speed = 4, Stepping = false, FixDirection = true });
        foreach (var action in actions) page.Actions.Add(action);
        entity.Pages.Add(page);
        return entity;
    }

    #endregion
}
