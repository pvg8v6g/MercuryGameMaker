namespace GameLibrary.Models.Actions;

/// <summary>
/// Water Splash: a splash in the water at an entity's feet (or the player's), for something falling or jumping in. Size
/// 0.3 is a footstep, 1 something dropped in, 2 a boulder; from 0.7 up drops fly out too. Nothing happens where it's dry.
/// </summary>
public partial class WaterSplashAction : PageAction, IEntityTargetAction
{
    public Guid? EntityId
    {
        get;
        set => SetField(ref field, value);
    }

    public string? TargetName
    {
        get;
        set => SetField(ref field, value);
    }

    public bool TargetsPlayer
    {
        get;
        set => SetField(ref field, value);
    }

    public double Size
    {
        get;
        set => SetField(ref field, value);
    } = 1;

    public override string ToString() => $"Water Splash: size {Size:0.##}\n    Entity: {this.TargetText()}";
}
