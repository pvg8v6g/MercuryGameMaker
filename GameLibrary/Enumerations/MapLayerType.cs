using GameLibrary.Attributes;
using MercuryLibrary.Enumerations;

namespace GameLibrary.Enumerations;

// the full map images, each one lives in Graphics\Maps\{type}\map{id}.png
public enum MapLayerType
{
    // below the environments (z -2), what shows through them, like the ocean floor under the water
    [MapLayer(Z = -300)]
    Underlayment,

    [MapLayer(Z = -100)]
    Ground,

    // cliffs and walls painted with the Terrain tool, on the ground and under everyone
    [MapLayer(Z = -98)]
    Cliffs,

    [MapLayer(Z = 100)]
    Parallax,

    // steady light: sunbeams through a window, a lamp that doesn't move
    [MapLayer(Z = 200, BlendMode = BlendMode.LinearDodge, IsLight = true)]
    Still,

    // flickering light: a hearth, torches, candles. A map can use both layers at once
    [MapLayer(Z = 200, BlendMode = BlendMode.LinearDodge, Flickers = true, IsLight = true)]
    Light,

    // cast shadows on the ground (cliffs, buildings), drawn just over the ground and under everyone. Its alpha also
    // darkens a character whose feet stand in it. Same z as the ground, it loads after it so it draws on top
    [MapLayer(Z = -1)]
    Shadow
}
