namespace GameLibrary.Enumerations;

/// <summary>
/// Whether the time of day tints a map. Auto tints outdoor maps and leaves interiors as they are. The clock and the
/// layers that show at night or by day follow the time everywhere, tinted or not.
/// </summary>
public enum MapDayTint
{
    Auto,
    On,
    Off
}
