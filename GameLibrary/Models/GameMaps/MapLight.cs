using GameLibrary.Enumerations;
using MercuryLibrary.WinUI3Components;

namespace GameLibrary.Models.GameMaps;

/// <summary>
/// A light placed on a map, drawn from code with no picture to paint. X/Y is the spot on the ground it stands over, in
/// unscaled map pixels, and Elevation how high above that ground it is, in levels. On a map with heights it lights the
/// world in 3D and stops at walls; without heights it is a soft circle.
/// </summary>
public partial class MapLight : PropertyChangedUpdater
{
    #region Properties

    public Guid Guid
    {
        get;
        set => SetField(ref field, value);
    } = Guid.NewGuid();

    // a name events find it by (Set Light lights every brazier called "Altar"), none for most lights
    public string? Name
    {
        get;
        set => SetField(ref field, value);
    }

    // the preset it was made from; changing the settings below keeps the kind
    public LightKind Kind
    {
        get;
        set => SetField(ref field, value);
    }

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

    // how high above the ground under it, in levels (a wall torch is about a third of a level up)
    public double Elevation
    {
        get;
        set => SetField(ref field, value);
    } = 0.3;

    // how far it reaches, in map pixels
    public double Radius
    {
        get;
        set => SetField(ref field, value);
    } = 240;

    // as #RRGGBB
    public string Color
    {
        get;
        set => SetField(ref field, value);
    } = "#FFB060";

    // 1 lifts the darkness fully at the light
    public double Intensity
    {
        get;
        set => SetField(ref field, value);
    } = 1.0;

    // how much of its reach is a soft edge, 0 to 1
    public double Softness
    {
        get;
        set => SetField(ref field, value);
    } = 0.8;

    // 0 steady to 1 a guttering flame, and how fast
    public double Flicker
    {
        get;
        set => SetField(ref field, value);
    }

    public double FlickerSpeed
    {
        get;
        set => SetField(ref field, value);
    } = 1.0;

    // when it shows: at night by default, fading in with the time of day's Lights level
    public LayerShows Shows
    {
        get;
        set => SetField(ref field, value);
    } = LayerShows.AtNight;

    // on a map with heights, anything standing in the way throws a shadow
    public bool CastsShadows
    {
        get;
        set => SetField(ref field, value);
    } = true;

    // how wide it shines in degrees (360 all round) and which way (0 east, 90 south)
    public double ConeWidth
    {
        get;
        set => SetField(ref field, value);
    } = 360;

    public double ConeDirection
    {
        get;
        set => SetField(ref field, value);
    } = 90;

    // whether it starts lit; Set Light turns it on and off in the game
    public bool IsOn
    {
        get;
        set => SetField(ref field, value);
    } = true;

    #endregion
}
