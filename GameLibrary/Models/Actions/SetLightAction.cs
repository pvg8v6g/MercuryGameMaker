using GameLibrary.Enumerations;

namespace GameLibrary.Models.Actions;

/// <summary>
/// Set Light: lights or puts out the lights with a name (every light on the map with it, and the lights carried by every
/// placed prop with it: light the altar's braziers), or gives the party's leader a lantern to carry or takes it away. It
/// can change their colour too, and fades over the fade time. What it sets stays, on every visit and in the save, until
/// another Set Light.
/// </summary>
public partial class SetLightAction : PageAction
{
    public LightTarget Target
    {
        get;
        set => SetField(ref field, value);
    }

    // the map whose lights change, none is the map the page runs on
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

    // the name the lights (or the placed props carrying them) share
    public string LightName
    {
        get;
        set => SetField(ref field, value);
    } = string.Empty;

    public LightSwitch Switch
    {
        get;
        set => SetField(ref field, value);
    }

    // the leader's lantern: the kind it is when lit (its colour, reach and flicker come from the kind)
    public LightKind LanternKind
    {
        get;
        set => SetField(ref field, value);
    } = LightKind.Lamp;

    public bool ChangeColor
    {
        get;
        set => SetField(ref field, value);
    }

    // as #RRGGBB
    public string Color
    {
        get;
        set => SetField(ref field, value);
    } = "#FFB060";

    /// <summary>Fade time in milliseconds (1000 = 1 second).</summary>
    public int FadeTime
    {
        get;
        set => SetField(ref field, value);
    } = 1000;

    public bool WaitForCompletion
    {
        get;
        set => SetField(ref field, value);
    }

    public override string ToString()
    {
        var what = Target == LightTarget.Leader
            ? "Leader's lantern"
            : string.IsNullOrEmpty(LightName) ? "(no light picked)" : LightName;
        var map = Target == LightTarget.Named && !string.IsNullOrEmpty(MapName) ? $" on {MapName}" : string.Empty;
        var change = Switch switch
        {
            LightSwitch.TurnOn => " on",
            LightSwitch.TurnOff => " off",
            LightSwitch.Toggle => " toggled",
            _ => string.Empty
        };
        var color = ChangeColor ? $", colour {Color}" : string.Empty;
        return $"Set Light: {what}{map}{change}{color}";
    }
}
