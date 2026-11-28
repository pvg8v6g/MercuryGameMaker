using GameLibrary.Enumerations;

namespace GameLibrary.Models.Movements;

/// <summary>
/// Arte projectiles only: the projectile goes for the nearest fighter on the chosen side and moves until it touches them,
/// following them if they move. With New Only it passes over every fighter it has already gone for or landed on, so Hit
/// steps after each of these chain an arte from fighter to fighter (chain lightning, a ricochet). When there's nobody it
/// can go for, the projectile goes away without landing. The fighter is picked by the game engine.
/// </summary>
public partial class MoveTowardFighterMovement : Movement
{
    public FighterSide Side
    {
        get;
        set => SetField(ref field, value);
    }

    // how far from the projectile a fighter can be, in tiles. 0 for anywhere on the field
    public int Tiles
    {
        get;
        set => SetField(ref field, Math.Max(0, value));
    } = 3;

    // passes over the fighters it has already gone for or landed on
    public bool NewOnly
    {
        get;
        set => SetField(ref field, value);
    } = true;

    // it always moves the projectile itself
    public override bool HasEntityTarget => false;

    public override string ToString()
    {
        var who = Side switch
        {
            FighterSide.Enemies => "Enemy",
            FighterSide.Allies => "Ally",
            _ => "Fighter"
        };
        var reach = Tiles <= 0 ? "anywhere" : $"{Tiles} {(Tiles == 1 ? "tile" : "tiles")}";
        return $"Move Toward Nearest {who} ({reach}{(NewOnly ? ", new only" : "")})";
    }
}
