namespace GameLibrary.Models.Actions;

/// <summary>
/// Set Prop Water: fills or empties the props that hold water (a trough, a barrel) carrying one name on a map, over the
/// fade time so the player watches it happen (the water chore). The map is this one unless another is picked. The fill
/// stays as set, on every visit and in the save, until another Set Prop Water.
/// </summary>
public partial class PropWaterAction : PageAction
{
    // the map the props are on, none is the map the page runs on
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

    // the name given to the placed props in the map editor; every prop with it changes together
    public string PropName
    {
        get;
        set => SetField(ref field, value);
    } = string.Empty;

    // how full, 0 (empty) to 1 (to the brim)
    public double Fill
    {
        get;
        set => SetField(ref field, value);
    } = 1.0;

    /// <summary>Fade time in milliseconds (1000 = 1 second).</summary>
    public int FadeTime
    {
        get;
        set => SetField(ref field, value);
    } = 2000;

    public bool WaitForCompletion
    {
        get;
        set => SetField(ref field, value);
    }

    public override string ToString()
    {
        var map = string.IsNullOrEmpty(MapName) ? string.Empty : $" on {MapName}";
        var name = string.IsNullOrEmpty(PropName) ? "(no prop picked)" : PropName;
        return $"Set Prop Water: {name} to {Fill * 100:0}%{map} over {FadeTime / 1000.0:0.#}s";
    }
}
