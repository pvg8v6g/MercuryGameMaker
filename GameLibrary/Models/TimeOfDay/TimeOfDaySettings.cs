using GameLibrary.Enumerations;
using GameLibrary.Utilities;
using Microsoft.UI;
using MercuryLibrary.WinUI3Components;
using Windows.UI;

namespace GameLibrary.Models.TimeOfDay;

/// <summary>
/// Day and night (System page). Off by default: a game that turns it on gets a clock that runs while the player walks
/// the maps (it stands still in menus, cutscenes and battles), four times of day that tint outdoor maps and light the
/// layers that show at night, and Set Time to change or stop the clock from a page.
/// </summary>
public class TimeOfDaySettings : PropertyChangedUpdater
{
    #region Properties

    public bool Enabled
    {
        get;
        set => SetField(ref field, value);
    }

    // how many real minutes one whole day takes while the clock runs
    public double MinutesPerDay
    {
        get;
        set => SetField(ref field, Math.Max(1, value));
    } = 24;

    // the hour a new game starts at
    public double StartHour
    {
        get;
        set => SetField(ref field, Math.Clamp(value, 0, 24));
    } = 8;

    // how many hours one time of day takes to blend into the next, ending at the next one's start
    public double BlendHours
    {
        get;
        set => SetField(ref field, Math.Clamp(value, 0, 12));
    } = 1;

    public List<DayPhaseSettings> Phases
    {
        get;
        set => SetField(ref field, value);
    } = DefaultPhases();

    #endregion

    #region Methods

    public static List<DayPhaseSettings> DefaultPhases() =>
    [
        new() { Phase = DayPhase.Dawn, StartHour = 6, Color = "#E8C4B0", Lights = 0.4 },
        new() { Phase = DayPhase.Day, StartHour = 8, Color = "#FFFFFF", Lights = 0 },
        new() { Phase = DayPhase.Dusk, StartHour = 18, Color = "#E0A07C", Lights = 0.6 },
        new() { Phase = DayPhase.Night, StartHour = 20, Color = "#4A5A8C", Lights = 1 }
    ];

    // the time of day the hour falls in, without the blend (what a Time condition checks)
    public DayPhase PhaseAt(double hour) => Current(hour).Phase.Phase;

    // the tint and how far the night layers are lit at the hour, blending into the next time of day over the hours
    // before it starts
    public (Color Tint, double Lights) LookAt(double hour)
    {
        var (phase, next, length) = Current(hour);
        var tint = phase.Color.ToColorOr(Colors.White);
        if (next is null) return (tint, phase.Lights);

        var blend = Math.Min(BlendHours, length);
        var until = Wrap(next.StartHour - Wrap(hour));
        if (blend <= 0 || until >= blend) return (tint, phase.Lights);

        var t = 1.0 - (until / blend);
        var to = next.Color.ToColorOr(Colors.White);
        return (Lerp(tint, to, t), phase.Lights + ((next.Lights - phase.Lights) * t));
    }

    #endregion

    #region Private Methods

    // the time of day the hour is in, the one after it, and how many hours the current one lasts
    private (DayPhaseSettings Phase, DayPhaseSettings? Next, double Length) Current(double hour)
    {
        var ordered = Phases.OrderBy(x => x.StartHour).ToArray();
        if (ordered.Length == 0) return (new DayPhaseSettings { Phase = DayPhase.Day }, null, 24);
        if (ordered.Length == 1) return (ordered[0], null, 24);

        var h = Wrap(hour);
        var index = Array.FindLastIndex(ordered, x => x.StartHour <= h);

        // before the first start of the day it is still the last one from the night before
        if (index < 0) index = ordered.Length - 1;
        var next = ordered[(index + 1) % ordered.Length];
        var length = Wrap(next.StartHour - ordered[index].StartHour);
        return (ordered[index], next, length == 0 ? 24 : length);
    }

    private static double Wrap(double hours) => ((hours % 24) + 24) % 24;

    // part way from one colour to another, t from 0 to 1
    public static Color Lerp(Color from, Color to, double t)
    {
        static byte Mix(byte a, byte b, double t) => (byte) Math.Round(a + ((b - a) * t));
        return Color.FromArgb(255, Mix(from.R, to.R, t), Mix(from.G, to.G, t), Mix(from.B, to.B, t));
    }

    #endregion
}
