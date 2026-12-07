using System.Collections.ObjectModel;
using MercuryLibrary.WinUI3Components;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace GameLibrary.Dialogue;

/// <summary>
/// What the backlog shows (DialogueBacklogView, DialogueSystem.md 8.9): the recent lines with their speakers' names and
/// faces, newest at the bottom, and whether there are more above or below. Filled on the ui thread only.
/// </summary>
public partial class DialogueBacklogModel : PropertyChangedUpdater
{
    #region Properties

    public bool IsOpen
    {
        get;
        set => SetField(ref field, value);
    }

    // newest first: the view turns the list over so the newest sits at the bottom and older lines are cut off at the top
    public ObservableCollection<DialogueBacklogEntry> Entries { get; } = [];

    public bool MoreAbove
    {
        get;
        set => SetField(ref field, value);
    }

    public bool MoreBelow
    {
        get;
        set => SetField(ref field, value);
    }

    public bool IsEmpty
    {
        get;
        set => SetField(ref field, value);
    }

    #endregion
}

/// <summary>One line in the backlog: who said it (a small face and the name) and the whole box's text, or the player's answer.</summary>
public partial class DialogueBacklogEntry(string? name, DialogueTextModel text, bool isAnswer, Brush nameBrush) : PropertyChangedUpdater
{
    #region Constants

    public const double FaceSize = 72;

    #endregion

    #region Properties

    public string? Name => name;

    public bool HasName => !string.IsNullOrEmpty(name);

    public Brush NameBrush => nameBrush;

    public DialogueTextModel Text => text;

    // the player's answer to a question, marked with the option arrow
    public bool IsAnswer => isAnswer;

    public ImageSource? Face
    {
        get;
        private set
        {
            if (SetField(ref field, value)) OnPropertyChanged(nameof(HasFace));
        }
    }

    public bool HasFace => Face is not null;

    public double FaceImageWidth { get; private set; } = FaceSize;

    public double FaceImageHeight { get; private set; } = FaceSize;

    public double FaceImageLeft { get; private set; }

    public double FaceImageTop { get; private set; }

    #endregion

    #region Methods

    // the face cell filling a small square, the same way the window's bust is placed
    public void SetFace(ImageSource? source, Rect cell, double sheetWidth, double sheetHeight)
    {
        if (source is null || cell.Width <= 0 || cell.Height <= 0)
        {
            Face = null;
            return;
        }

        var scale = FaceSize / Math.Max(cell.Width, cell.Height);
        FaceImageWidth = sheetWidth * scale;
        FaceImageHeight = sheetHeight * scale;
        FaceImageLeft = -cell.X * scale;
        FaceImageTop = -cell.Y * scale;
        OnPropertyChanged(nameof(FaceImageWidth));
        OnPropertyChanged(nameof(FaceImageHeight));
        OnPropertyChanged(nameof(FaceImageLeft));
        OnPropertyChanged(nameof(FaceImageTop));
        Face = source;
    }

    #endregion
}
