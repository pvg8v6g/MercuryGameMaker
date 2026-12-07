using GameLibrary.Models;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace GameLibrary.Dialogue;

/// <summary>An icon's picture for text: its sheet and the cell on it.</summary>
public sealed record DialogueIconImage(ImageSource Source, Rect Cell, double SheetWidth, double SheetHeight);

/// <summary>
/// Text shown by DialogueTextBehavior: the pieces in their styles, and how many letters are typed so far. The whole
/// text is laid out at once and the letters not yet typed are drawn invisible, so nothing moves as it types.
/// Made anywhere, but Revealed and the icons are only changed on the ui thread once it's shown.
/// </summary>
public sealed class DialogueTextModel(IReadOnlyList<DialoguePiece> pieces, DialoguePalette palette)
{
    #region Events

    // the typed letters or the icons changed, the text is drawn again
    public event EventHandler? Changed;

    #endregion

    #region Properties

    public IReadOnlyList<DialoguePiece> Pieces => pieces;

    public DialoguePalette Palette => palette;

    public int Length { get; } = pieces.Sum(x => x.Length);

    // how many letters show, everything to begin with (an option, a preview)
    public int Revealed
    {
        get;
        set
        {
            value = Math.Clamp(value, 0, Length);
            if (field == value) return;
            field = value;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    } = int.MaxValue;

    // the icons' pictures, made on the ui thread; an icon without one takes its space but shows nothing
    public IReadOnlyDictionary<GameIcon, DialogueIconImage> Icons { get; private set; } = new Dictionary<GameIcon, DialogueIconImage>();

    #endregion

    #region Methods

    public void SetIcons(IReadOnlyDictionary<GameIcon, DialogueIconImage> icons)
    {
        Icons = icons;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    // the icons the text shows, for the host to make pictures of
    public IEnumerable<GameIcon> IconsUsed() => pieces.Select(x => x.Icon).OfType<GameIcon>().Distinct();

    #endregion
}
