using GameLibrary.Models.Movements;

namespace GameEngine.Models.Battle;

/// <summary>
/// What a projectile's route asked the battle to do since the battle last looked. The route system only notes the
/// Detonate, Hit, Activate Arte and Activate Random Arte steps here, and the battle runner acts on them after the systems
/// have run, so nothing is added to or taken off the map while the systems are walking through it. Only an arte
/// projectile in a battle has IsProjectile set, so on the story maps those steps are still skipped.
/// </summary>
public class ProjectileState
{
    public bool IsProjectile { get; set; }

    // the route reached a Detonate step: the route stops there and the projectile goes off
    public bool Detonated { get; set; }

    // a Move Toward Fighter step found nobody to go for: the route stops there and the projectile goes away without landing
    public bool Fizzled { get; set; }

    // what lands where the projectile is, in the order the steps were reached, and the projectile keeps going: an arte's
    // Guid for Activate Arte (or the arte Activate Random Arte drew), null for a Hit step (the projectile's own arte)
    public Queue<Guid?> Landings { get; } = [];

    // Place Randomly moved it in one jump, so the next contact check starts fresh from where it landed
    public bool Jumped { get; set; }

    // the battle's answer to who a Move Toward Fighter step goes for, set when the projectile is fired
    public IProjectileTargets? Targets { get; set; }

    // the fighter a Move Toward Fighter step is going for
    public MapEntity? Chasing { get; set; }

    // the fighters it has gone for or landed on, which New Only passes over
    public HashSet<MapEntity> Touched { get; } = [];
}

/// <summary>
/// Who a projectile's Move Toward Fighter step can go for. The battle runner answers, since only it knows the sides.
/// </summary>
public interface IProjectileTargets
{
    // the nearest fighter the step can go for from where the projectile is, null when there's nobody
    MapEntity? Nearest(MapEntity projectile, MoveTowardFighterMovement step);

    // whether the fighter is still up to be gone for
    bool IsStanding(MapEntity fighter);
}
