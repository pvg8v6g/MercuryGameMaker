namespace GameLibrary.Enumerations;

// the point on its target's picture an animation is placed from: every cell, shockwave, heat, bolt and effect is
// moved from there
public enum AnimationAnchor
{
    Middle, // the middle of the picture
    Feet, // the bottom of the picture, where the target stands, so a ground slam lands at the feet of anyone
    Head // the top of the picture
}
