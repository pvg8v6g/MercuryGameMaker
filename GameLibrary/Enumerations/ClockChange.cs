namespace GameLibrary.Enumerations;

/// <summary>What Set Time does to the clock: leaves it as it was, stops it at the new time, or starts it again.</summary>
public enum ClockChange
{
    Keep,
    Stop,
    Run
}
