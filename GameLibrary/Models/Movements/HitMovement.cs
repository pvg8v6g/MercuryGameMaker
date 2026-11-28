namespace GameLibrary.Models.Movements;

/// <summary>
/// Arte projectiles only: the projectile's own arte lands where the projectile is, and the projectile keeps going. Detonate
/// does the same but ends the projectile. A run of Hit steps with waits between them lands an arte several times (a
/// flurry on one spot), and Hit after each Move Toward Fighter lands it on every fighter it chains to.
/// The landing itself is handled by the game engine.
/// </summary>
public partial class HitMovement : Movement
{
    // it always acts on the projectile itself
    public override bool HasEntityTarget => false;

    public override string ToString() => "Hit";
}
