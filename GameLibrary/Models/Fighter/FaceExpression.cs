using MercuryLibrary.WinUI3Components;

namespace GameLibrary.Models.Fighter;

/// <summary>
/// One of an actor's dialogue faces: the expression name lines pick it by (*(eyeroll)*) and the large transparent
/// portrait the dialogue bust shows. The battle HUD keeps using the small face sheet (FaceName / FaceIndex).
/// </summary>
public partial class FaceExpression : PropertyChangedUpdater
{
    public string Name
    {
        get;
        set => SetField(ref field, value);
    } = string.Empty;

    // relative to the game folder, such as Reference\Rusk\faces\transparent\rusk_face_6_eyeroll.png
    public string? Image
    {
        get;
        set => SetField(ref field, value);
    }

    public override string ToString() => Name;
}
