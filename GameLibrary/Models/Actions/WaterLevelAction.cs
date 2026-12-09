namespace GameLibrary.Models.Actions;

/// <summary>
/// Set Water Level: moves one body of water's level (the water areas with that name), in area levels, over the fade time
/// so the player can watch it go down or come up. The map is this one unless another is picked (a lever in a control
/// room draining the Dam). The level stays as set, on every visit and in the save, until another Set Water Level.
/// </summary>
public partial class WaterLevelAction : PageAction
{
    // the map whose water changes, none is the map the page runs on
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

    // the body of water: the name its water areas share
    public string Body
    {
        get;
        set => SetField(ref field, value);
    } = string.Empty;

    public double Level
    {
        get;
        set => SetField(ref field, value);
    } = -1;

    /// <summary>Fade time in milliseconds (1000 = 1 second).</summary>
    public int FadeTime
    {
        get;
        set => SetField(ref field, value);
    } = 8000;

    public bool WaitForCompletion
    {
        get;
        set => SetField(ref field, value);
    }

    public override string ToString()
    {
        var map = string.IsNullOrEmpty(MapName) ? string.Empty : $" on {MapName}";
        var body = string.IsNullOrEmpty(Body) ? "(no water picked)" : Body;
        return $"Set Water Level: {body} to {Level:0.##}{map} over {FadeTime / 1000.0:0.#}s";
    }
}
