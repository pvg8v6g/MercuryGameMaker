using GameLibrary.Enumerations;
using MercuryLibrary.WinUI3Components;

namespace GameLibrary.Models.TimeOfDay;

/// <summary>
/// One time of day: the hour it starts, the colour the map is multiplied by (white leaves it as it is), and how far
/// the layers that show at night are lit (0 off, 1 fully on; layers that show by day get the rest).
/// </summary>
public class DayPhaseSettings : PropertyChangedUpdater
{
    public DayPhase Phase
    {
        get;
        set => SetField(ref field, value);
    }

    // 0 to 24, a fraction is part of an hour (5.5 is half past five)
    public double StartHour
    {
        get;
        set => SetField(ref field, Math.Clamp(value, 0, 24));
    }

    public string Color
    {
        get;
        set => SetField(ref field, value);
    } = "#FFFFFF";

    public double Lights
    {
        get;
        set => SetField(ref field, Math.Clamp(value, 0, 1));
    }
}
