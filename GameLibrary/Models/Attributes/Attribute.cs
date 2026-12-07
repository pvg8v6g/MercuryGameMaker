namespace GameLibrary.Models.Attributes;

public partial class Attribute : BaseModel
{
    #region Properties

    public bool IsMagicBased
    {
        get;
        set => SetField(ref field, value);
    }

    // for an element: what loops on a fighter casting an arte of this element (fire gathering in the hands), instead of
    // the game's cast animation. An arte with its own cast animation plays that. Unused on an attribute
    public Guid? CastAnimation
    {
        get;
        set => SetField(ref field, value);
    }

    #endregion
}
