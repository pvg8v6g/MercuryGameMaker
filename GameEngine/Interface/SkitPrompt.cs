using GameEngine.Scenes;
using GameLibrary.Enumerations;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace GameEngine.Interface;

/// <summary>
/// The skit prompt (DialogueSystem.md 11.3): a small panel that slides into a corner offering an optional skit, with
/// the key to press, the word "Skit" and the skit's title. The game doesn't stop for it. The skit service shows and
/// hides it; this only slides it in and out. Runs on the game loop; the view shows it through its properties.
/// </summary>
public partial class SkitPrompt : ScreenLayer
{
    #region Constants

    // how far it slides in from, and how much of the way it moves each update
    private const double SlideDistance = 48;

    private const double SlideStep = 1 / 10.0;

    #endregion

    #region Fields

    private readonly DispatcherQueue _dispatcher = DispatcherQueue.GetForCurrentThread();

    // game loop only: 0 out of sight, 1 in place
    private double _slide;
    private bool _wanted;
    private bool _fromRight = true;

    #endregion

    #region Properties

    public override bool PausesGame => false;

    // what the view shows, changed on the ui thread only
    public string Key
    {
        get;
        private set => SetField(ref field, value);
    } = string.Empty;

    public string Word
    {
        get;
        private set => SetField(ref field, value);
    } = string.Empty;

    public string Title
    {
        get;
        private set => SetField(ref field, value);
    } = string.Empty;

    public HorizontalAlignment Horizontal
    {
        get;
        private set => SetField(ref field, value);
    } = HorizontalAlignment.Right;

    public VerticalAlignment Vertical
    {
        get;
        private set => SetField(ref field, value);
    } = VerticalAlignment.Bottom;

    public double Offset
    {
        get;
        private set => SetField(ref field, value);
    } = SlideDistance;

    public double Opacity
    {
        get;
        private set => SetField(ref field, value);
    }

    // game loop: on screen or sliding in
    public bool IsShowing => _wanted;

    #endregion

    #region Methods

    /// <summary>Slides the prompt in (game loop). Showing it again while it's up changes nothing.</summary>
    public void Show(string key, string word, string title, ScreenCorner corner)
    {
        if (_wanted) return;

        _wanted = true;
        _fromRight = corner is ScreenCorner.TopRight or ScreenCorner.BottomRight;
        var horizontal = _fromRight ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        var vertical = corner is ScreenCorner.TopLeft or ScreenCorner.TopRight ? VerticalAlignment.Top : VerticalAlignment.Bottom;
        _dispatcher.TryEnqueue(() =>
        {
            Key = key;
            Word = word;
            Title = title;
            Horizontal = horizontal;
            Vertical = vertical;
            IsOpen = true;
        });
    }

    /// <summary>Slides the prompt out (game loop).</summary>
    public void Hide() => _wanted = false;

    public override void Update(GameCamera camera)
    {
        var target = _wanted ? 1.0 : 0.0;
        if (Math.Abs(_slide - target) < 0.001) return;

        _slide = target > _slide ? Math.Min(1, _slide + SlideStep) : Math.Max(0, _slide - SlideStep);

        // eased, so it settles into the corner
        var eased = 1 - ((1 - _slide) * (1 - _slide));
        var offset = (1 - eased) * SlideDistance * (_fromRight ? 1 : -1);
        var gone = _slide <= 0;
        _dispatcher.TryEnqueue(() =>
        {
            Offset = offset;
            Opacity = eased;
            if (gone) IsOpen = false;
        });
    }

    #endregion
}
