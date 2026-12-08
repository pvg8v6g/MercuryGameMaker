namespace GameLibrary.Enumerations;

/// <summary>
/// When a map layer shows. At Night fades a layer in as the light goes (lamps, lit windows) and By Day fades it out
/// (sunbeams through a window). How far it shows follows the time of day's Lights level, so dusk is half lit.
/// </summary>
public enum LayerShows
{
    Always,
    AtNight,
    ByDay
}
