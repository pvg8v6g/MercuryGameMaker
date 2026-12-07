using System.Collections.ObjectModel;
using GameEngine.Scenes;
using GameEngine.Services.GameState;
using GameEngine.Services.Input;
using GameEngine.Services.Start;
using GameEngine.Services.Talk;
using GameLibrary.Enumerations;
using GameLibrary.Services.GameData;
using MercuryLibrary.WinUI3Components;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media;
using VirtualKey = Windows.System.VirtualKey;

namespace GameEngine.Interface;

/// <summary>
/// Talk Check (DialogueSystem.md 6, the debug view): answers "why isn't this talk showing?" during a test play from the
/// editor. F2 on the map opens it; it lists every talk one character owns, best first, with where it stands (Ready,
/// Refused, Hidden, Expired) and why, and marks the one that plays if the player talks to them now. Left and Right
/// change character (everyone who owns a talk, in or out of the party), Up and Down scroll, Escape or F2 closes. Never
/// opens in a real game. Runs on the game loop; the view shows it through its properties.
/// </summary>
public partial class TalkCheck(
    IInputService inputService,
    IStartService startService,
    IGameDataService gameDataService,
    IGameStateService gameStateService,
    TalkBoardService talkBoardService,
    LocationTagService locationTagService) : ScreenLayer
{
    #region Constants

    public const VirtualKey OpenKey = VirtualKey.F2;

    // how many talks show at once; Up and Down scroll through the rest
    private const int ShownRows = 9;

    #endregion

    #region Fields

    private readonly DispatcherQueue _dispatcher = DispatcherQueue.GetForCurrentThread();
    private readonly MenuKeys _keys = new(inputService);

    private volatile bool _active;
    private bool _openWasDown = true;
    private Direction? _lastSide;
    private Guid[] _actors = [];
    private int _actor;
    private int _scroll;
    private IReadOnlyList<TalkReport> _reports = [];

    #endregion

    #region Properties

    public override bool PausesGame => true;

    public string ActorText
    {
        get;
        private set => SetField(ref field, value);
    } = string.Empty;

    public string StatusText
    {
        get;
        private set => SetField(ref field, value);
    } = string.Empty;

    public string ScrollText
    {
        get;
        private set => SetField(ref field, value);
    } = string.Empty;

    public ObservableCollection<TalkCheckRow> Rows { get; } = [];

    #endregion

    #region Methods

    /// <summary>Opens the panel when F2 has just gone down in a test play. Called from the map's update while it runs.</summary>
    public void TryOpen()
    {
        var down = inputService.IsDown(OpenKey);
        var pressed = down && !_openWasDown;
        _openWasDown = down;
        if (!pressed || _active || !startService.IsTest || gameStateService.IsPlayerBusy || gameStateService.Battle is not null) return;

        // everyone who owns a talk, in database order, the party's first
        var owners = gameDataService.Conversations.Select(x => x.Owner).OfType<Guid>().ToHashSet();
        _actors = [.. gameDataService.Actors.Select(x => x.Guid).Where(owners.Contains)
            .OrderBy(x => gameStateService.ActiveParty.Contains(x) ? 0 : 1)];
        if (_actors.Length == 0) return;

        _actor = 0;
        _keys.Hold();
        _lastSide = inputService.Direction;
        _active = true;
        Show(true);
    }

    public override void Update(GameCamera camera)
    {
        if (!_active) return;

        var press = _keys.Read();
        var openDown = inputService.IsDown(OpenKey);
        var openPressed = openDown && !_openWasDown;
        _openWasDown = openDown;

        if (press.Cancel || openPressed)
        {
            _active = false;
            _dispatcher.TryEnqueue(() => IsOpen = false);
            return;
        }

        // Left and Right change character once per press
        var side = inputService.Direction is Direction.Left or Direction.Right ? inputService.Direction : null;
        var turned = side is not null && side != _lastSide;
        _lastSide = side;
        if (turned)
        {
            _actor = (_actor + (side == Direction.Left ? -1 : 1) + _actors.Length) % _actors.Length;
            Show(true);
            return;
        }

        if (press.Up || press.Down)
        {
            var most = Math.Max(0, _reports.Count - ShownRows);
            var scroll = Math.Clamp(_scroll + (press.Up ? -1 : 1), 0, most);
            if (scroll == _scroll) return;
            _scroll = scroll;
            Show(false);
        }
    }

    #endregion

    #region Private Methods

    // works out the character's talks (when they change character) and shows the rows in view
    private void Show(bool refresh)
    {
        var actor = _actors[_actor];
        if (refresh)
        {
            _reports = talkBoardService.Explain(actor);
            _scroll = 0;
        }

        var name = gameStateService.Actors.GetValueOrDefault(actor)?.Name ?? gameDataService.Actors.FirstOrDefault(x => x.Guid == actor)?.Name ?? "?";
        var actorText = $"◀  {name}  ▶   ({_actor + 1} of {_actors.Length})";
        var status = Status(actor);
        var rows = _reports.Skip(_scroll).Take(ShownRows).Select(x => new TalkCheckRow(x)).ToArray();
        var scrollText = _reports.Count == 0 ? "They own no talks." :
            _reports.Count <= ShownRows ? $"{_reports.Count} talks" : $"Talks {_scroll + 1}-{_scroll + rows.Length} of {_reports.Count}   ·   Up and Down to scroll";

        _dispatcher.TryEnqueue(() =>
        {
            ActorText = actorText;
            StatusText = status;
            ScrollText = scrollText;
            Rows.Clear();
            foreach (var row in rows) Rows.Add(row);
            IsOpen = true;
        });
    }

    // what holds for every talk here: in the party or not, the place's tags, the chapter, pacing, and blocked talking
    private string Status(Guid actor)
    {
        List<string> parts = [gameStateService.ActiveParty.Contains(actor) ? "In the party" : "Not in the party"];

        var tags = locationTagService.Current();
        parts.Add(tags.Count > 0 ? $"Here: {string.Join(", ", tags)}" : "Here: no tags");

        if (gameDataService.Relationships.ChapterVariable is { Length: > 0 } chapter)
        {
            var value = gameStateService.Variables.GetValueOrDefault(chapter, string.Empty);
            parts.Add($"{chapter} = {(value.Length > 0 ? value : "(empty)")}");
        }

        if (talkBoardService.HasHadNewTalk(actor)) parts.Add("Had their new talk (rest to refresh)");
        if (talkBoardService.IsBlocked) parts.Add("Talking is blocked here");
        return string.Join("   ·   ", parts);
    }

    #endregion
}

/// <summary>One talk in the Talk Check panel: its key and title, its state in colour, and why. Ui thread only.</summary>
public partial class TalkCheckRow(TalkReport report) : PropertyChangedUpdater
{
    #region Fields

    private static readonly Brush ReadyBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0x8F, 0xD6, 0x8A));
    private static readonly Brush RefusedBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0xF0, 0xA8, 0x5A));
    private static readonly Brush HiddenBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0xB8, 0xBC, 0xC6));
    private static readonly Brush ExpiredBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0x70, 0x74, 0x7E));
    private static readonly Brush NextEdge = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0xF2, 0xD5, 0x8A));
    private static readonly Brush PlainEdge = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0x3A, 0x3F, 0x4A));

    #endregion

    #region Properties

    public string Title { get; } = report.Conversation.Title is { Length: > 0 } title && title != report.Conversation.Key
        ? $"{report.Conversation.Key}   {title}"
        : report.Conversation.Key;

    public string State { get; } = $"{report.State}   ·   {report.Conversation.Kind}   ·   priority {report.Conversation.Priority}";

    public string Reason { get; } = report.Reason;

    public Brush StateBrush { get; } = report.State switch
    {
        TalkState.Ready => ReadyBrush,
        TalkState.Refused => RefusedBrush,
        TalkState.Hidden => HiddenBrush,
        _ => ExpiredBrush
    };

    // the talk that plays next is outlined in gold
    public Brush Edge { get; } = report.PlaysNext ? NextEdge : PlainEdge;

    #endregion
}
