using System.Collections.ObjectModel;
using GameLibrary.Enumerations;

namespace GameLibrary.Models.Animations;

public partial class Animation : BaseModel
{
    #region Properties

    // drawn behind every character and prop, over the ground, so busy battles aren't buried under effects
    public bool PlaysBehind
    {
        get;
        set => SetField(ref field, value);
    }

    // the point on the target's picture it's placed from. Pictures differ in height (a 48 x 96 hero, a 48 x 48 slime),
    // so a ground slam placed from the feet lands at the feet of anyone, where one placed from the middle wouldn't
    public AnimationAnchor Anchor
    {
        get;
        set => SetField(ref field, value);
    }

    // leans its Effekseer effects back, in degrees, to lay them toward the ground: the packs are drawn flat-on for
    // RPG Maker's straight-ahead camera, so a magic circle faces the screen like a coin held up, where a 3/4 game
    // wants it lying under the feet. About 60 makes a circle half as tall as it is wide. Things that rise get shorter
    // as it leans, so it suits circles and rings more than pillars and bolts. Cells, shockwaves, heat and lightning
    // are flat drawings and stay as drawn
    public double Tilt
    {
        get;
        set => SetField(ref field, value);
    }

    public ObservableCollection<AnimationEffect> Effects
    {
        get;
        set => SetField(ref field, value);
    } = [];

    // the target tinted on some frames (a poison animation turning the character green), the frame order doesn't matter
    public ObservableCollection<AnimationTint> TargetTints
    {
        get;
        set => SetField(ref field, value);
    } = [];

    // shockwaves sent out from the target, each starting on its frame
    public ObservableCollection<AnimationShockwave> Shockwaves
    {
        get;
        set => SetField(ref field, value);
    } = [];

    // heat shimmering around the target, each starting on its frame
    public ObservableCollection<AnimationHeatHaze> HeatHazes
    {
        get;
        set => SetField(ref field, value);
    } = [];

    // lightning drawn from code, each starting on its frame
    public ObservableCollection<AnimationLightning> Lightnings
    {
        get;
        set => SetField(ref field, value);
    } = [];

    // smoke clouds drawn from code, each starting on its frame
    public ObservableCollection<AnimationSmoke> Smokes
    {
        get;
        set => SetField(ref field, value);
    } = [];

    // Effekseer effects drawn live around the target, each starting on its frame
    public ObservableCollection<AnimationEffekseer> Effekseers
    {
        get;
        set => SetField(ref field, value);
    } = [];

    // lights it gives off, each starting on its frame (a fireball lighting the dark it flies through)
    public ObservableCollection<AnimationLight> Lights
    {
        get;
        set => SetField(ref field, value);
    } = [];

    // sounds played on their frame, an animation can be only sounds
    public ObservableCollection<AnimationSound> Sounds
    {
        get;
        set => SetField(ref field, value);
    } = [];

    // the last frame anything happens on: a cell, a tint, a sound, or a shockwave, heat, lightning, smoke, effect or light still going
    public int LastFrame()
    {
        return Effects.Select(x => x.Frame)
            .Concat(TargetTints.Select(x => x.Frame))
            .Concat(Sounds.Select(x => x.Frame))
            .Concat(Shockwaves.Select(x => x.LastFrame))
            .Concat(HeatHazes.Select(x => x.LastFrame))
            .Concat(Lightnings.Select(x => x.LastFrame))
            .Concat(Smokes.Select(x => x.LastFrame))
            .Concat(Effekseers.Select(x => x.LastFrame))
            .Concat(Lights.Select(x => x.LastFrame))
            .DefaultIfEmpty(0)
            .Max();
    }

    // the height its 0,0 sits at on a target picture that starts at top and is height tall
    public double AnchorY(double top, double height) => Anchor switch
    {
        AnimationAnchor.Feet => top + height,
        AnimationAnchor.Head => top,
        _ => top + (height / 2.0)
    };

    #endregion
}
