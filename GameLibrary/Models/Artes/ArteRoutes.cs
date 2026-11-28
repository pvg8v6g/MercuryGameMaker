using GameLibrary.Models.Actions;
using GameLibrary.Models.Movements;

namespace GameLibrary.Models.Artes;

/// <summary>
/// What an arte's projectiles do, read from their routes the way the battle walks them: the top page with no conditions
/// (or the top page), and only that page's own movement routes. The battle, the AI and the editor all read routes
/// through here so they agree on it.
/// </summary>
public static class ArteRoutes
{
    /// <summary>
    /// The routes a projectile walks in a battle, in order.
    /// </summary>
    public static IEnumerable<EntityMovementAction> Of(Entity projectile)
    {
        var page = projectile.Pages.OrderByDescending(x => x.Id).FirstOrDefault(x => x.Conditions.Count == 0)
                   ?? projectile.Pages.OrderByDescending(x => x.Id).FirstOrDefault();
        return page?.Actions.OfType<EntityMovementAction>().Where(x => x.EntityId is null) ?? [];
    }

    /// <summary>
    /// Every arte the steps can activate: the Activate Arte steps' artes and every arte an Activate Random Arte step can
    /// draw.
    /// </summary>
    public static IEnumerable<Guid> Activated(IEnumerable<Movement> steps)
    {
        foreach (var step in steps)
        {
            switch (step)
            {
                case ActivateArteMovement { ArteId: { } id }:
                    yield return id;
                    break;
                case ActivateRandomArteMovement draw:
                    foreach (var id in draw.ArteIds) yield return id;
                    break;
            }
        }
    }

    /// <summary>
    /// Whether the arte has projectiles and none of them ever leaves the spot it's fired from: no step of theirs moves
    /// them. Such an arte lands around its user like one without projectiles (it only uses the projectile to activate
    /// other artes, draw one at random or land more than once), so the AI judges its reach the same way.
    /// </summary>
    public static bool StaysPut(Arte arte) => arte.Projectiles.Count > 0 && !arte.Projectiles.Any(Moves);

    /// <summary>
    /// Whether any step the projectile walks in a battle takes it somewhere else.
    /// </summary>
    public static bool Moves(Entity projectile) => Of(projectile).SelectMany(x => x.Route).Any(Moves);

    // a step that takes the projectile somewhere else
    private static bool Moves(Movement step) => step is StepCountMovement or MoveTowardMovement or MoveAwayMovement or MoveTowardFighterMovement or PlaceRandomlyMovement;
}
