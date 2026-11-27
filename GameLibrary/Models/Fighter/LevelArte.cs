using MercuryLibrary.WinUI3Components;

namespace GameLibrary.Models.Fighter;

/*
 * an arte an actor learns on reaching a level. One at or below the actor's starting level is known when you meet them
 */
public partial class LevelArte : PropertyChangedUpdater
{
    #region Properties

    public Guid? ArteGuid
    {
        get;
        set => SetField(ref field, value);
    }

    public int Level
    {
        get;
        set => SetField(ref field, value);
    } = 1;

    #endregion
}
