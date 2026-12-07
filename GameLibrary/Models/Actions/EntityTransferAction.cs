using GameLibrary.Enumerations;
using MercuryLibrary.Extensions;

namespace GameLibrary.Models.Actions;

public partial class EntityTransferAction : PageAction, IEntityTargetAction
{
    public Guid? EntityId
    {
        get;
        set => SetField(ref field, value);
    }

    // the player (the party leader) instead of an entity
    public bool TargetsPlayer
    {
        get;
        set => SetField(ref field, value);
    }

    // the picked entity as "001: name" for the action list, none for the page's own entity
    public string? TargetName
    {
        get;
        set => SetField(ref field, value);
    }

    public Guid? MapId
    {
        get;
        set => SetField(ref field, value);
    }

    public string? MapName
    {
        get;
        set => SetField(ref field, value);
    }

    /// <summary>
    /// The spot in map pixels, like Move Toward: where the top left of its feet (its first hitbox) ends up, exactly.
    /// Any pixel works, not only a tile's corner.
    /// </summary>
    public int X
    {
        get;
        set => SetField(ref field, value);
    }

    public int Y
    {
        get;
        set => SetField(ref field, value);
    }

    public Direction Direction
    {
        get;
        set => SetField(ref field, value);
    } = Direction.Down;

    public override string ToString()
    {
        var result = $"Transfer Entity: {this.TargetText()}";
        if (!MapName.IsNullOrEmpty()) result += $"\n    Map: {MapName}";
        result += $"\n    To: {X}, {Y} px\n    Facing: {Direction}";
        return result;
    }
}
