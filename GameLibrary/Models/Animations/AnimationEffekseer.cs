using MercuryLibrary.ImageComponents;
using MercuryLibrary.WinUI3Components;

namespace GameLibrary.Models.Animations;

/// <summary>
/// An Effekseer effect (.efkefc) an animation plays, starting on a frame: particles drawn live by Effekseer instead of
/// cells from a sheet. File is under Graphics\Effekseer, with the effect's Texture, Model and Materials folders next to
/// it, the way the packs ship them. It plays around the middle of the target, moved by X and Y (unscaled map pixels,
/// like the cells), and turns with the animation, so an arte that moves and rotates one animation turns it too.
/// The effect has no sound of its own: an animation plays the pack's sound from its Sounds.
/// </summary>
public class AnimationEffekseer : PropertyChangedUpdater
{
    #region Constants

    // the packs are made for RPG Maker MZ's 816 x 624 screen, and MZ sizes an effect by the screen's height. Sizing
    // every effect for that height keeps it the size it is in the pack's videos next to a 48 pixel tile, whatever the
    // size of the game's window. The map's scale makes it bigger with everything else
    public const float ReferenceHeight = 624f;

    #endregion

    #region Properties

    public int Frame
    {
        get;
        set => SetField(ref field, value);
    } = 1;

    // the effect, from Graphics\Effekseer (e.g. "EVFX Slash\EVFX02_01_SanguineEdge.efkefc")
    public string? File
    {
        get;
        set => SetField(ref field, value);
    }

    // how many frames it plays at normal speed (60 is a second). The animation ends after its last frame, so an
    // effect that never ends on its own (an aura) stops here
    public int Length
    {
        get;
        set => SetField(ref field, Math.Max(1, value));
    } = 60;

    public double X
    {
        get;
        set => SetField(ref field, value);
    }

    public double Y
    {
        get;
        set => SetField(ref field, value);
    }

    // 1 is the effect's size in the pack's videos
    public double Scale
    {
        get;
        set => SetField(ref field, value);
    } = 1.0;

    // 1 is normal speed, 2 plays it twice as fast (and over half the frames)
    public double Speed
    {
        get;
        set => SetField(ref field, value <= 0 ? 1.0 : value);
    } = 1.0;

    // turns it clockwise, in degrees. A swing made for an arte that turns with its user faces down here, and the arte
    // turns it for left, right and up
    public double Rotate
    {
        get;
        set => SetField(ref field, value);
    }

    #endregion

    #region Methods

    // the last frame it shows on
    public int LastFrame => Frame + Math.Max(1, (int) Math.Ceiling(Length / Speed)) - 1;

    // the effect's settings on its sprite, for the scale the map is drawn at. turn and mirror are the animation's own
    // (an arte's placement for the way its user faces): Effekseer mirrors after it turns, so a mirrored effect turns
    // the other way to end up where a mirror before the turn puts it
    public void ApplyTo(EffekseerEffect effect, string path, double scale, double turn = 0, bool mirror = false)
    {
        effect.EffectPath = path;
        effect.Scale = (float) (Scale * scale);
        effect.Speed = (float) Speed;
        effect.RotateZ = (float) (mirror ? Rotate - turn : Rotate + turn);
        effect.Mirror = mirror;
        effect.ReferenceHeight = ReferenceHeight;
    }

    #endregion
}
