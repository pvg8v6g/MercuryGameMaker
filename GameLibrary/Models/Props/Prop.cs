using System.Collections.ObjectModel;
using GameLibrary.Enumerations;
using GameLibrary.Models.Areas;
using GameLibrary.Models.GameMaps;

namespace GameLibrary.Models.Props;

/// <summary>
/// One entry of the props catalogue (Props\{guid}.data): a tree, rock, ruin arch and so on that can be placed on maps.
/// Everything here is set once and every placed copy of the prop uses it.
/// </summary>
public partial class Prop : BaseModel
{
    #region Properties

    // the picture, in Graphics\Props
    public string? ImageName
    {
        get;
        set => SetField(ref field, value);
    }

    // what blocks movement (a tree's trunk, not its leaves), offsets from the picture's top left like a character's hitboxes
    public ObservableCollection<Area> Footprint { get; init; } = [];

    // characters sort against the prop at the bottom of its picture, this moves that line up (negative) or down
    public int SortOffset
    {
        get;
        set => SetField(ref field, value);
    }

    // how much of the bottom of the picture is in the ground (roots, the base of a rock), in pixels
    public int BuryDepth
    {
        get;
        set => SetField(ref field, value);
    }

    // how far above the ground line the picture fades in, so it blends into the grass instead of a hard edge
    public int BuryFeather
    {
        get;
        set => SetField(ref field, value);
    } = 6;

    // flat props (rugs, puddles, floor stones) are always drawn under the characters and never sorted
    public bool Flat
    {
        get;
        set => SetField(ref field, value);
    }

    // an animated prop (swaying sea grass, a turning waterwheel) is a strip of equal frames side by side in one
    // picture, played in a loop. 1 is a still picture
    public int Frames
    {
        get;
        set => SetField(ref field, value);
    } = 1;

    // how long each frame shows, in milliseconds
    public int FrameTime
    {
        get;
        set => SetField(ref field, value);
    } = 120;

    // underwater props (seaweed, rocks on the sea floor) are drawn on the underlayment, under the ground, the water
    // and its ripples, so the water moves over them. They never sort with the characters
    public bool Underwater
    {
        get;
        set => SetField(ref field, value);
    }

    // how it takes part in the water: holds it (a trough), stands in it (a post) or floats on it (a barrel)
    public PropWater Water
    {
        get;
        set => SetField(ref field, value);
    }

    // how full every placed copy is, 0 (empty) to 1 (to the brim)
    public double WaterFill
    {
        get;
        set => SetField(ref field, value);
    } = 1.0;

    // how the held water looks
    public WaterStylePreset WaterStyle
    {
        get;
        set => SetField(ref field, value);
    } = WaterStylePreset.ClearRiver;

    // how deep a floating prop sits in the water, in the picture's pixels from its base
    public int WaterDraft
    {
        get;
        set => SetField(ref field, value);
    } = 4;

    // the lights it carries (a torch's flame, a lamp post's lamp), so every placed copy lights itself. X/Y is where the
    // light shows in the picture, from its top left (the first frame's). The prop stands on the ground at the bottom
    // of its picture, so how high the light is comes from the picture and Elevation isn't used
    public ObservableCollection<MapLight> Lights { get; init; } = [];

    #endregion

    #region Methods

    // the frame count, never less than one
    public int FrameCount() => Math.Max(1, Frames);

    #endregion
}
