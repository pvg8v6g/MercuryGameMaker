using GameLibrary.Enumerations;

namespace GameLibrary.Models.Actions;

/// <summary>
/// Set Time: puts the clock at an hour (or moves it forward, a night at the inn), and can stop it there until another
/// Set Time starts it again, so a story beat always happens at the time it was written for. The tint fades to the
/// new time over the fade time.
/// </summary>
public partial class TimeOfDayAction : PageAction
{
    // on: the hours are added to the time it is now. Off: the clock is set to the hour
    public bool MoveForward
    {
        get;
        set => SetField(ref field, value);
    }

    public int Hour
    {
        get;
        set => SetField(ref field, Math.Clamp(value, 0, MoveForward ? 240 : 23));
    } = 20;

    public int Minute
    {
        get;
        set => SetField(ref field, Math.Clamp(value, 0, 59));
    }

    public ClockChange Clock
    {
        get;
        set => SetField(ref field, value);
    }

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
        var time = MoveForward ? $"forward {Hour}h {Minute:00}m" : $"{Hour:00}:{Minute:00}";
        var clock = Clock switch
        {
            ClockChange.Stop => ", clock stops",
            ClockChange.Run => ", clock runs",
            _ => string.Empty
        };
        return $"Set Time: {time}{clock}";
    }
}
