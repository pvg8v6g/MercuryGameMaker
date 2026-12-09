using GameLibrary.Enumerations;
using MercuryLibrary.WinUI3Components;

namespace GameLibrary.Models.GameMaps;

/// <summary>
/// How a map's water looks. Where the water is and how full it is comes from the map's water areas, each with its own
/// depth, flow, shore and water level (areas with the same name are one body of water and share their level).
/// </summary>
public class WaterSettings : PropertyChangedUpdater
{
    #region Properties

    public WaterStylePreset Style
    {
        get;
        set => SetField(ref field, value);
    }

    // a web of light on the floor of the shallows along the shore
    public bool ShowRipples
    {
        get;
        set => SetField(ref field, value);
    } = true;

    #endregion
}
