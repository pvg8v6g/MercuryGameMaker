using GameLibrary.Models.GameMaps;

namespace GameLibrary.Models.Modules;

/// <summary>
/// A light the entity carries while this page is active: a guard's torch, a miner's lantern, a glowing wisp. It goes
/// wherever the entity walks. The light's X/Y is how far it is from the middle of the entity's feet (unscaled pixels,
/// usually 0, 0), and its Elevation how high it is held, in levels.
/// </summary>
public partial class LightModule : Module
{
    public MapLight Light
    {
        get;
        set => SetField(ref field, value);
    } = new() { X = 0, Y = 0, Elevation = 0.25, Shows = Enumerations.LayerShows.Always };
}
