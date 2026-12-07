using GameLibrary.Enumerations;

namespace GameLibrary.Models.Movements;

public partial class MoveTowardMovement : Movement
{
    /// <summary>Determines whether the movement targets the player, an entity, or a location. These options are mutually exclusive.</summary>
    public MovementTarget TargetType
    {
        get;
        set => SetField(ref field, value);
    }

    /// <summary>The entity to move toward. When null (and not targeting the player) the location is used.</summary>
    public int? TargetEntityId
    {
        get;
        set => SetField(ref field, value);
    }

    /// <summary>
    /// The location in map pixels: where the top left of the walker's feet (its first hitbox) ends up, exactly. 336, 384
    /// on a 48 grid puts the feet at the top of tile 7, 8. Any pixel works, not only a tile's corner.
    /// </summary>
    public int TargetX
    {
        get;
        set => SetField(ref field, value);
    }

    public int TargetY
    {
        get;
        set => SetField(ref field, value);
    }

    /// <summary>
    /// The location is counted from the top left of the entity whose route this is (a door, the stairs) instead of
    /// the map's corner, so the route still works when that entity is moved or made from a common entity.
    /// </summary>
    public bool FromSelf
    {
        get;
        set => SetField(ref field, value);
    }

    public override string ToString() => TargetType switch
    {
        MovementTarget.Player => "Move Toward Player",
        MovementTarget.Entity => $"Move Toward Entity {TargetEntityId:000}",
        MovementTarget.ThisEntity => "Move Toward This Entity (lines up next to it)",
        _ => $"Move Toward Location: {TargetX}, {TargetY} px{(FromSelf ? " from this entity" : string.Empty)}"
    };
}
