using GameEngine.Models;
using GameEngine.Pages;
using GameEngine.Scenes;
using GameEngine.Services.Dialogue;
using GameEngine.Services.GameState;
using GameLibrary.Dialogue;
using GameLibrary.Models.Actions;
using GameLibrary.Models.Modules;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Graphics;
using GameLibrary.Utilities;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace GameEngine.Interface;

/// <summary>
/// Speech bubbles (DialogueSystem.md 8.10): a Bubble block's lines shown over the speaker's head instead of in the
/// window. Each line types out, stays long enough to read, fades, and the next one follows. Several blocks can play at
/// once (two townspeople chatting); later bubbles are moved up so they don't cover earlier ones. Bubbles follow their
/// speaker, stay on screen at the edges, and hide (and wait) while the dialogue window is open. They never ask
/// questions: a Bubble block's question is left out.
/// The speaker: the party leader's lines go over the player, everyone else's over the entity whose page it is.
/// Runs on the game loop and shows on the ui thread through Model, which DialogueBubblesView draws.
/// </summary>
public class DialogueBubbles(
    IGameDataService gameDataService,
    IGameStateService gameStateService,
    IGraphicsService graphicsService,
    InterfaceImages interfaceImages,
    GameDialogueValues values,
    DialogueWindow window) : ScreenLayer
{
    #region Constants

    // a bubble stays this long, and a little longer for each letter, after it's typed
    private const int HoldBase = 1200;

    private const int HoldPerLetter = 55;

    private const int HoldMost = 6000;

    private const int FadeTime = 300;

    // the bubble's tail touches the top of the character's picture this far down
    private const double HeadOverlap = 4;

    // a tile's size in map pixels, for an entity with no picture
    private const double TilePixels = 48;

    #endregion

    #region Fields

    private readonly DispatcherQueue _dispatcher = DispatcherQueue.GetForCurrentThread();
    private readonly List<Track> _tracks = [];

    // ui thread only
    private readonly DialoguePictures _pictures = new(graphicsService, interfaceImages);

    private bool _hidden;

    #endregion

    #region Properties

    public override bool PausesGame => false;

    // what the view shows, changed on the ui thread only
    public DialogueBubblesModel Model { get; } = new();

    #endregion

    #region Methods

    /// <summary>Starts a Bubble block. False when it has no lines, and the page just carries on.</summary>
    public bool Play(PageRun run, DialogueAction action)
    {
        var script = DialogueParser.Parse(action.Script);
        if (script.Boxes.Count == 0) return false;

        _tracks.Add(new Track(run, action, script.Boxes));
        return true;
    }

    /// <summary>Whether this page's Bubble block is still showing.</summary>
    public bool IsPlaying(PageRun run, DialogueAction action) => _tracks.Any(x => x.Run == run && x.Action == action);

    /// <summary>Takes every bubble away at once (the map changed).</summary>
    public void Stop()
    {
        foreach (var track in _tracks) Remove(track);
        _tracks.Clear();
    }

    public override void Update(GameCamera camera)
    {
        if (_tracks.Count == 0) return;

        // the window is talking: the bubbles hide and wait
        var hidden = window.IsShowing;
        if (hidden != _hidden)
        {
            _hidden = hidden;
            Ui(() => Model.IsVisible = !hidden);
        }

        if (hidden) return;

        foreach (var track in _tracks.ToArray())
        {
            if (track.Entity.IsErased)
            {
                Remove(track);
                _tracks.Remove(track);
                continue;
            }

            if (!Advance(track))
            {
                Remove(track);
                _tracks.Remove(track);
            }
        }

        Place(camera);
    }

    #endregion

    #region Lines

    // false when the block's last bubble has faded
    private bool Advance(Track track)
    {
        if (track.Bubble is null && !NextPage(track)) return false;

        var bubble = track.Bubble!;
        switch (track.Phase)
        {
            case BubblePhase.Typing:
                Type(track, bubble);
                break;
            case BubblePhase.Holding:
                if (--track.Counter <= 0)
                {
                    track.Phase = BubblePhase.Fading;
                    track.Counter = Math.Max(1, gameDataService.Updates(FadeTime));
                    track.FadeUpdates = track.Counter;
                }

                break;
            case BubblePhase.Fading:
                var opacity = Math.Max(0, --track.Counter / (double) track.FadeUpdates);
                var model = bubble.Model;
                Ui(() => model.Opacity = opacity);
                if (track.Counter > 0) break;

                Remove(track);
                track.Bubble = null;
                return NextPage(track);
        }

        return true;
    }

    // the next page of the line showing, or the block's next line; false when there's nothing left
    private bool NextPage(Track track)
    {
        if (track.Pages.Count > 0 && track.PageIndex < track.Pages.Count - 1)
        {
            track.PageIndex++;
            Show(track);
            return true;
        }

        while (++track.BoxIndex < track.Boxes.Count)
        {
            var box = track.Boxes[track.BoxIndex];
            var (pieces, marks) = DialogueLayout.Resolve(box.Runs, values);
            if (pieces.Count == 0) continue;

            var actor = box.Speaker is { } speaker ? values.Speaker(speaker) : null;
            track.Name = actor?.Name;
            track.Target = actor is not null && gameStateService.ActiveParty.FirstOrDefault() == actor.Guid && gameStateService.Player is { } player
                ? player
                : track.Entity;
            track.Pages = DialogueLayout.Paginate(pieces, marks, DialogueBubbleLayout.TextWidth, DialogueBubbleLayout.MaxLines, DialogueBubbleLayout.FontSize);
            track.PageIndex = 0;
            Show(track);
            return true;
        }

        return false;
    }

    private void Show(Track track)
    {
        var page = track.Pages[track.PageIndex];
        var (textWidth, lines) = DialogueLayout.Measure(page.Pieces, DialogueBubbleLayout.TextWidth, DialogueBubbleLayout.FontSize);
        var size = DialogueBubbleLayout.SizeFor(textWidth, lines, track.Name is not null);

        var palette = DialoguePalette.From(gameDataService.GameSettings);
        DialogueTextModel text = new(page.Pieces, palette) { Revealed = 0 };
        DialogueBubbleModel model = new() { Name = track.Name, Text = text, Opacity = 1 };

        track.Bubble = new Bubble(model, page, size);
        track.Phase = BubblePhase.Typing;
        track.Typed = 0;
        track.Shown = 0;
        track.MarkIndex = 0;
        track.PauseUpdates = 0;

        // no typing at all: the bubble shows at once
        if (gameDataService.GameSettings.TextSpeed <= 0)
        {
            track.Shown = page.Length;
            text.Revealed = page.Length;
        }

        _dispatcher.TryEnqueue(() =>
        {
            model.NameBrush = new SolidColorBrush(palette.Highlight);
            Model.Bubbles.Add(model);
            _pictures.LoadIcons(text).Forget();
        });
    }

    // the letters come at the text speed, stopping at a {pause}; a {wait} has no key to wait for, so it's passed over
    private void Type(Track track, Bubble bubble)
    {
        var page = bubble.Page;
        var speed = gameDataService.GameSettings.TextSpeed;

        if (speed > 0 && track.Shown < page.Length)
        {
            if (track.PauseUpdates > 0)
            {
                track.PauseUpdates--;
                return;
            }

            var letter = Math.Min(track.Shown, page.Length - 1);
            var factor = SpeedAt(page, letter);
            track.Typed += speed * gameDataService.FrameRate / 1000.0 * factor;
            var target = Math.Min(page.Length, (int) track.Typed);

            var before = track.Shown;
            while (true)
            {
                if (track.MarkIndex < page.Marks.Count && page.Marks[track.MarkIndex].At <= track.Shown)
                {
                    var mark = page.Marks[track.MarkIndex++];
                    if (mark.Kind != DialogueRunKind.Pause) continue;
                    track.PauseUpdates = gameDataService.Updates((int) (mark.Seconds * 1000));
                    if (track.PauseUpdates > 0) break;
                    continue;
                }

                if (track.Shown >= target) break;
                track.Shown++;
            }

            if (track.PauseUpdates > 0) track.Typed = track.Shown;
            if (track.Shown != before)
            {
                var text = bubble.Model.Text;
                var shown = track.Shown;
                Ui(() => text?.Revealed = shown);
            }

            if (track.Shown < page.Length) return;
        }

        track.Phase = BubblePhase.Holding;
        track.Counter = gameDataService.Updates(Math.Min(HoldMost, HoldBase + (HoldPerLetter * page.Length)));
    }

    // {slow} and {fast} at this letter
    private static double SpeedAt(DialoguePage page, int letter)
    {
        var at = 0;
        foreach (var piece in page.Pieces)
        {
            if (letter < at + piece.Length)
            {
                return piece.Style.Speed switch
                {
                    DialogueTextSpeed.Slow => 0.5,
                    DialogueTextSpeed.Fast => 2,
                    _ => 1
                };
            }

            at += piece.Length;
        }

        return 1;
    }

    #endregion

    #region Placing

    // every bubble over its speaker's head, in the order they started, each kept clear of the ones before it
    private void Place(GameCamera camera)
    {
        var screenWidth = gameDataService.GameWidth;
        var screenHeight = gameDataService.GameHeight;
        List<Rect> taken = [];
        List<(DialogueBubbleModel Model, double X, double Y, Size Size, double TailX)> placed = [];

        foreach (var track in _tracks)
        {
            if (track.Bubble is not { } bubble || track.Target is not { } target || Head(target, camera) is not { } head) continue;

            var (x, y, tailX) = DialogueBubbleLayout.Place(head, bubble.Size, screenWidth, screenHeight, taken);
            taken.Add(new Rect(x, y, bubble.Size.Width, bubble.Size.Height));
            placed.Add((bubble.Model, x, y, bubble.Size, tailX));
        }

        if (placed.Count == 0) return;
        Ui(() =>
        {
            foreach (var (model, x, y, size, tailX) in placed) model.Place(x, y, size.Width, size.Height, tailX);
        });
    }

    // the top middle of the character's picture on screen, or of the tile it stands on when it has none
    private Point? Head(MapEntity entity, GameCamera camera)
    {
        var scale = gameDataService.ScaleFactor;
        if (entity.State<CharacterImageState>().Sprite is { } sprite)
        {
            return new Point(
                sprite.X + (sprite.Width * scale / 2.0) - camera.X,
                sprite.Y + (HeadOverlap * scale) - camera.Y);
        }

        if (entity.GetModule<PositionModule>() is not { } position) return null;
        var tile = TilePixels * scale;
        return new Point(position.X + (tile / 2.0) - camera.X, position.Y - (double) camera.Y);
    }

    #endregion

    #region Private Methods

    private void Remove(Track track)
    {
        if (track.Bubble is not { } bubble) return;
        var model = bubble.Model;
        Ui(() => Model.Bubbles.Remove(model));
    }

    private void Ui(Action action) => _dispatcher.TryEnqueue(() => action());

    #endregion

    #region Types

    private enum BubblePhase
    {
        Typing,
        Holding,
        Fading
    }

    private sealed record Bubble(DialogueBubbleModel Model, DialoguePage Page, Size Size);

    // one Bubble block playing
    private sealed class Track(PageRun run, DialogueAction action, IReadOnlyList<DialogueBox> boxes)
    {
        public PageRun Run { get; } = run;

        public DialogueAction Action { get; } = action;

        public MapEntity Entity { get; } = run.Entity;

        public IReadOnlyList<DialogueBox> Boxes { get; } = boxes;

        public int BoxIndex { get; set; } = -1;

        public List<DialoguePage> Pages { get; set; } = [];

        public int PageIndex { get; set; }

        public string? Name { get; set; }

        public MapEntity? Target { get; set; }

        public Bubble? Bubble { get; set; }

        public BubblePhase Phase { get; set; }

        public int Counter { get; set; }

        public int FadeUpdates { get; set; } = 1;

        public double Typed { get; set; }

        public int Shown { get; set; }

        public int MarkIndex { get; set; }

        public int PauseUpdates { get; set; }
    }

    #endregion
}
