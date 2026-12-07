using GameLibrary.Commands;
using GameLibrary.Models.Fighter;
using Microsoft.UI.Xaml.Media;
using MercuryLibrary.WinUI3Components;

namespace GameMaker.UX.Models.ActorsPage;

/// <summary>
/// One of an actor's dialogue faces on the Dialogue tab: its picture, the name lines pick it by, and its number
/// (lines can pick it by number too, and the first is the default).
/// </summary>
public partial class ActorFaceModel(FaceExpression face, ImageSource? picture, Action<ActorFaceModel> remove) : PropertyChangedUpdater
{
    #region Properties

    public FaceExpression Face => face;

    public ImageSource? Picture => picture;

    public bool IsMissing => picture is null;

    public string Image => face.Image ?? string.Empty;

    public int Number
    {
        get;
        set
        {
            if (SetField(ref field, value)) OnPropertyChanged(nameof(Label));
        }
    }

    public string Label => Number == 1 ? "1 · default" : $"{Number}";

    #endregion

    #region Commands

    public RelayCommand RemoveCommand => new(() => remove(this));

    #endregion
}
