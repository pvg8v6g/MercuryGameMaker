using GameLibrary.Models;
using GameLibrary.Services.Graphics;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Foundation;

namespace GameLibrary.Dialogue;

/// <summary>
/// Loads the pictures a dialogue box shows (busts and inline icons) and puts them on its DialogueBoxModel. Each
/// picture is made once and kept. Ui thread only: the game's window and the editor's preview each have one.
/// </summary>
public class DialoguePictures(IGraphicsService graphicsService, InterfaceImages interfaceImages)
{
    #region Constants

    // the bust is decoded smaller than the 1024 px portraits, it's shown at 340
    private const int BustDecodeWidth = 512;

    #endregion

    #region Fields

    private readonly Dictionary<string, BitmapImage> _pictures = [];
    private readonly Dictionary<string, (double Width, double Height)> _sizes = [];

    // bumped for each speaker or face shown, so a slower picture from before doesn't land over a newer one
    private int _speaker;

    #endregion

    #region Methods

    /// <summary>Shows the speaker's name and bust on the box. A missing picture shows no bust rather than failing.</summary>
    public async Task ShowSpeaker(DialogueBoxModel box, string? name, DialogueBust? bust, bool onRight)
    {
        var speaker = ++_speaker;
        box.Name = name;
        box.BustOnRight = onRight;

        var picture = await Bust(bust);
        if (speaker != _speaker) return;

        if (picture is not { } found)
        {
            box.SetBust(null, Rect.Empty, 0, 0);
            return;
        }

        box.SetBust(found.Picture, found.Cell, found.Width, found.Height);
    }

    /// <summary>Shows the one answering a question across from the speaker, or nobody.</summary>
    public async Task ShowChooser(DialogueBoxModel box, DialogueBust? bust, bool onRight)
    {
        box.ChooserOnRight = onRight;
        if (await Bust(bust) is not { } found)
        {
            box.SetChooser(null, Rect.Empty, 0, 0);
            return;
        }

        box.SetChooser(found.Picture, found.Cell, found.Width, found.Height);
    }

    /// <summary>Shows a speaker's small face on a backlog line, or none.</summary>
    public async Task ShowFace(DialogueBacklogEntry entry, DialogueBust? bust)
    {
        if (await Bust(bust) is not { } found)
        {
            entry.SetFace(null, Rect.Empty, 0, 0);
            return;
        }

        entry.SetFace(found.Picture, found.Cell, found.Width, found.Height);
    }

    /// <summary>A bust's picture, the part of it to show and the picture's size, for the skit's busts. Null when it can't be found.</summary>
    public Task<(BitmapImage Picture, Rect Cell, double Width, double Height)?> Load(DialogueBust? bust) => Bust(bust);

    /// <summary>Loads the icons a piece of text shows, once.</summary>
    public async Task LoadIcons(DialogueTextModel text)
    {
        var icons = text.IconsUsed().ToArray();
        if (icons.Length > 0 && text.Icons.Count == 0) text.SetIcons(await Icons(icons));
    }

    public async Task<IReadOnlyDictionary<GameIcon, DialogueIconImage>> Icons(IEnumerable<GameIcon> icons)
    {
        Dictionary<GameIcon, DialogueIconImage> images = [];
        foreach (var icon in icons.Distinct())
        {
            if (await interfaceImages.IconCell(icon) is not { } found) continue;
            var (path, cell) = found;
            var (width, height) = await Size(path);
            images[icon] = new DialogueIconImage(Picture(path, false), cell, width, height);
        }

        return images;
    }

    #endregion

    #region Private Methods

    // a portrait is shown whole, a face sheet only the face's cell
    private async Task<(BitmapImage Picture, Rect Cell, double Width, double Height)?> Bust(DialogueBust? bust)
    {
        if (bust is null) return null;

        string path;
        Rect cell;
        if (bust.Path is { } portrait)
        {
            if (!File.Exists(portrait)) return null;
            path = portrait;
            var (portraitWidth, portraitHeight) = await Size(path);
            cell = new Rect(0, 0, portraitWidth, portraitHeight);
        }
        else if (await interfaceImages.FaceCell(bust.Sheet, bust.Index) is { } face)
        {
            (path, cell) = face;
        }
        else
        {
            return null;
        }

        var (width, height) = await Size(path);
        return (Picture(path, bust.Path is not null), cell, width, height);
    }

    private BitmapImage Picture(string path, bool portrait)
    {
        if (_pictures.TryGetValue(path, out var picture)) return picture;

        picture = new BitmapImage();
        if (portrait) picture.DecodePixelWidth = BustDecodeWidth;
        picture.UriSource = new Uri(path);
        _pictures[path] = picture;
        return picture;
    }

    private async Task<(double Width, double Height)> Size(string path)
    {
        if (_sizes.TryGetValue(path, out var size)) return size;
        size = await graphicsService.GetImageDimensions(path);
        _sizes[path] = size;
        return size;
    }

    #endregion
}
