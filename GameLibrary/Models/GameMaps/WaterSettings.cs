using GameLibrary.Enumerations;
using MercuryLibrary.WinUI3Components;

namespace GameLibrary.Models.GameMaps;

/// <summary>
/// A map's water: where its surface is and how it looks. Where the water is comes from the map's water areas, each with
/// its own depth, flow and shore.
///
/// Level is a height in the same units as area levels (one level is one step of the ground, 0 is the map's ground). A
/// water area's banks are at its own level and its floor is Depth below that, so wherever the water level is above the
/// floor there's water, as deep as the difference. A level a little under 0 fills water dug into the ground nearly to the
/// brim; lowering it drains the water and the waterline pulls back across the sloping shore.
/// </summary>
public class WaterSettings : PropertyChangedUpdater
{
    #region Properties

    public double Level
    {
        get;
        set => SetField(ref field, value);
    } = -0.15;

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
