using System.Collections.ObjectModel;
using GameEngine.Pages;
using GameEngine.Scenes;
using GameLibrary.Dialogue;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Graphics;
using GameLibrary.Utilities;
using MercuryLibrary.WinUI3Components;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media;

namespace GameEngine.Interface;

/// <summary>
/// How a skit looks (DialogueSystem.md 11.5): the field stops and dims, the skit's people (one to six or more) stand side
/// by side across the screen as large busts above the text, the one speaking lit, a little forward and drawn in front
/// of the others, everyone else dimmed. With many people the busts get smaller and overlap a little. A line's
/// expression changes that person's bust. A banner with the skit's title opens it, and a short fade closes it. The
/// words show in the shared dialogue window (as a dim strip at the bottom, no border), which hands each line's speaker
/// here. Runs on the game loop; the view
/// shows it through Busts and the fade.
/// </summary>
public partial class SkitStage(IGameDataService gameDataService, IGraphicsService graphicsService, InterfaceImages interfaceImages) : ScreenLayer
{
    #region Constants

    private const int FadeMilliseconds = 350;

    private const int BannerMilliseconds = 2200;

    private const int BannerFadeMilliseconds = 400;

    // how far the speaking bust moves toward lit and forward each update
    private const double LiftStep = 0.2;

    // a bust may be this much wider than its share of the screen, so a crowd overlaps a little rather than shrinking
    private const double Overlap = 1.25;

    #endregion

    #region Fields

    private readonly DispatcherQueue _dispatcher = DispatcherQueue.GetForCurrentThread();

    // ui thread only
    private readonly DialoguePictures _pictures = new(graphicsService, interfaceImages);

    // game loop only
    private Phase _phase = Phase.Closed;
    private PageRun? _run;
    private int _counter;
    private int _banner;
    private bool _skipping;
    private Guid[] _actors = [];
    private double[] _lifts = [];
    private Guid? _speaking;

    #endregion

    #region Properties

    public override bool PausesGame => true;

    // what the view shows, changed on the ui thread only
    public ObservableCollection<SkitBust> Busts { get; } = [];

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

    // the dim behind the busts and the busts themselves fade in and out together
    public double Fade
    {
        get;
        private set => SetField(ref field, value);
    }

    public double DimOpacity => Fade * 0.65;

    public double BannerOpacity
    {
        get;
        private set => SetField(ref field, value);
    }

    // game loop: the stage has faded in and the skit's actions may run
    public bool IsReady => _phase == Phase.Playing;

    // game loop: nothing on stage (it has faded out)
    public bool IsDone => _phase == Phase.Closed;

    // game loop: the skip key may end this skit
    public bool CanSkip { get; private set; }

    #endregion

    #region Methods

    /// <summary>Whether this page is the playing skit: its blocks show on the stage.</summary>
    public bool Owns(PageRun run) => _run is not null && _run == run;

    /// <summary>Whether this skit is being skipped: its blocks show nothing, its other actions still run.</summary>
    public bool IsSkipping(PageRun run) => _skipping && Owns(run);

    /// <summary>Opens the stage for a skit with its people, left to right, each with the face they start with.</summary>
    public void Open(PageRun run, string word, string title, IReadOnlyList<(Guid Actor, DialogueBust? Bust)> members, bool canSkip)
    {
        _run = run;
        _phase = Phase.FadingIn;
        _counter = 0;
        _banner = 0;
        _skipping = false;
        _speaking = null;
        _actors = [.. members.Select(x => x.Actor)];
        _lifts = new double[_actors.Length];
        CanSkip = canSkip;

        // the busts share the width, each centred in its share, standing on the dim strip's top edge; full size while
        // they fit, smaller when there are many
        var width = gameDataService.GameWidth;
        var share = members.Count == 0 ? 0 : width / members.Count;
        var size = Math.Min(DialogueBoxModel.BustSize, share * Overlap);
        var top = gameDataService.GameHeight - DialogueBoxModel.EdgeBottom - DialogueBoxModel.DimHeight - size + 2;
        var places = members.Select((x, i) => (x.Actor, x.Bust, Left: (share * (i + 0.5)) - (size / 2))).ToArray();

        _dispatcher.TryEnqueue(() =>
        {
            Busts.Clear();
            foreach (var (actor, bust, left) in places)
            {
                SkitBust shown = new(actor, left, top, size);
                Busts.Add(shown);
                Show(shown, bust).Forget();
            }

            Word = word;
            Title = title;
            SetFade(0);
            BannerOpacity = 1;
            IsOpen = true;
        });
    }

    /// <summary>A line starts: its speaker is lit (nobody for narration or someone not on stage) and shows the line's face.</summary>
    public void Speak(Guid? actor, DialogueBust? bust)
    {
        if (_phase == Phase.Closed) return;

        _speaking = actor;
        if (actor is not { } guid || !_actors.Contains(guid)) return;

        // the speaker is drawn last, in front of anyone they overlap
        _dispatcher.TryEnqueue(() =>
        {
            var index = IndexOf(guid);
            if (index < 0) return;

            var shown = Busts[index];
            if (index < Busts.Count - 1) Busts.Move(index, Busts.Count - 1);
            if (bust is not null) Show(shown, bust).Forget();
        });
    }

    /// <summary>Ends the skit early: its lines stop showing, its other actions still run so the story stays the same.</summary>
    public void Skip() => _skipping = true;

    /// <summary>The skit is over: the stage fades out.</summary>
    public void End()
    {
        if (_phase is Phase.Closed or Phase.FadingOut) return;

        _counter = _phase == Phase.FadingIn ? _counter : Updates(FadeMilliseconds);
        _phase = Phase.FadingOut;
    }

    public override void Update(GameCamera camera)
    {
        if (_phase == Phase.Closed) return;

        var fade = Math.Max(1, Updates(FadeMilliseconds));
        switch (_phase)
        {
            case Phase.FadingIn:
                _counter++;
                var rising = Math.Min(1, _counter / (double) fade);
                Ui(() => SetFade(rising));
                if (_counter >= fade) _phase = Phase.Playing;
                break;
            case Phase.FadingOut:
                _counter--;
                var level = Math.Max(0, _counter / (double) fade);
                Ui(() => SetFade(level));
                if (_counter <= 0) Close();
                return;
        }

        UpdateBanner();
        UpdateLifts();
    }

    #endregion

    #region Private Methods

    // the banner stays a moment, then fades
    private void UpdateBanner()
    {
        var shown = Updates(BannerMilliseconds);
        var fade = Math.Max(1, Updates(BannerFadeMilliseconds));
        if (_banner > shown + fade) return;

        _banner++;
        if (_banner <= shown) return;

        var opacity = Math.Max(0, 1 - ((_banner - shown) / (double) fade));
        _dispatcher.TryEnqueue(() => BannerOpacity = opacity);
    }

    // the speaker moves toward lit and forward, everyone else back toward dimmed
    private void UpdateLifts()
    {
        for (var i = 0; i < _lifts.Length; i++)
        {
            var target = _speaking == _actors[i] ? 1.0 : 0.0;
            if (Math.Abs(_lifts[i] - target) < 0.001) continue;

            _lifts[i] = target > _lifts[i] ? Math.Min(target, _lifts[i] + LiftStep) : Math.Max(target, _lifts[i] - LiftStep);
            var actor = _actors[i];
            var lift = _lifts[i];
            _dispatcher.TryEnqueue(() =>
            {
                if (IndexOf(actor) is var index and >= 0) Busts[index].Lift = lift;
            });
        }
    }

    private void Close()
    {
        _phase = Phase.Closed;
        _run = null;
        _skipping = false;
        _speaking = null;
        _actors = [];
        _lifts = [];
        _dispatcher.TryEnqueue(() =>
        {
            Busts.Clear();
            SetFade(0);
            BannerOpacity = 0;
            IsOpen = false;
        });
    }

    // where an actor's bust is in the drawing order (ui thread)
    private int IndexOf(Guid actor)
    {
        for (var i = 0; i < Busts.Count; i++)
        {
            if (Busts[i].Actor == actor) return i;
        }

        return -1;
    }

    private void SetFade(double value)
    {
        Fade = value;
        OnPropertyChanged(nameof(DimOpacity));
    }

    private async Task Show(SkitBust shown, DialogueBust? bust)
    {
        if (await _pictures.Load(bust) is not { } found)
        {
            shown.SetPicture(null, Windows.Foundation.Rect.Empty, 0, 0);
            return;
        }

        shown.SetPicture(found.Picture, found.Cell, found.Width, found.Height);
    }

    private void Ui(Action action) => _dispatcher.TryEnqueue(() => action());

    private int Updates(int milliseconds) => gameDataService.Updates(milliseconds);

    #endregion

    #region Types

    private enum Phase
    {
        Closed,
        FadingIn,
        Playing,
        FadingOut
    }

    #endregion
}

/// <summary>
/// One person on the skit stage: who it is, where the bust stands and how big it is, its picture (a whole portrait, or a
/// cell of a face sheet, placed so the cell fills the bust), and how lit and forward it is (0 dimmed and back, 1
/// speaking). Ui thread only.
/// </summary>
public partial class SkitBust(Guid actor, double left, double top, double size) : PropertyChangedUpdater
{
    #region Constants

    private const double DimmedOpacity = 0.45;

    private const double ForwardScale = 0.06;

    private const double ForwardRise = 14;

    #endregion

    #region Properties

    public Guid Actor { get; } = actor;

    public double Left { get; } = left;

    public double Top { get; } = top;

    public double Size { get; } = size;

    public Windows.Foundation.Rect Bounds => new(0, 0, Size, Size);

    public ImageSource? Picture
    {
        get;
        private set => SetField(ref field, value);
    }

    public double ImageWidth { get; private set; } = size;

    public double ImageHeight { get; private set; } = size;

    public double ImageLeft { get; private set; }

    public double ImageTop { get; private set; }

    public double Lift
    {
        get;
        set
        {
            if (!SetField(ref field, value)) return;
            OnPropertyChanged(nameof(Opacity));
            OnPropertyChanged(nameof(Scale));
            OnPropertyChanged(nameof(Rise));
        }
    }

    public double Opacity => DimmedOpacity + ((1 - DimmedOpacity) * Lift);

    public double Scale => 1 + (ForwardScale * Lift);

    public double Rise => -ForwardRise * Lift;

    #endregion

    #region Methods

    public void SetPicture(ImageSource? source, Windows.Foundation.Rect cell, double sheetWidth, double sheetHeight)
    {
        if (source is null || cell.Width <= 0 || cell.Height <= 0)
        {
            Picture = null;
            return;
        }

        var scale = Size / Math.Max(cell.Width, cell.Height);
        ImageWidth = sheetWidth * scale;
        ImageHeight = sheetHeight * scale;
        ImageLeft = -cell.X * scale;
        ImageTop = -cell.Y * scale;
        OnPropertyChanged(nameof(ImageWidth));
        OnPropertyChanged(nameof(ImageHeight));
        OnPropertyChanged(nameof(ImageLeft));
        OnPropertyChanged(nameof(ImageTop));
        Picture = source;
    }

    #endregion
}
