using VirtualKey = Windows.System.VirtualKey;
using GameEngine.Pages;
using GameEngine.Scenes;
using GameEngine.Services.Dialogue;
using GameEngine.Services.GameState;
using GameEngine.Services.Input;
using GameLibrary.Dialogue;
using GameLibrary.Enumerations;
using GameLibrary.Models;
using GameLibrary.Models.Actions;
using GameLibrary.Models.Fighter;
using GameLibrary.Models.Media;
using GameLibrary.Models.Modules;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Graphics;
using GameLibrary.Services.Location;
using GameLibrary.Services.Media;
using GameLibrary.Utilities;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace GameEngine.Interface;

/// <summary>
/// The dialogue window (DialogueSystem.md 8.8, 8.9, 8.13): plays a Dialogue block box by box, typing each page, and
/// asks the block's question at the end. Runs on the game loop (typing, keys, answers) and shows on the ui thread
/// through its Box, which DialogueBoxView draws. Back-to-back blocks with only instant actions between them keep the
/// window open. The map keeps running behind it; the page that's talking holds the player. A playing skit's blocks
/// always show at the bottom on a dim strip (no window border), their speakers' busts stand on the skit stage instead,
/// and every page moves on by itself once it's had time to be read (a question still waits for its answer).
/// </summary>
public partial class DialogueWindow(
    IGameDataService gameDataService,
    IGameStateService gameStateService,
    ILocationService locationService,
    IGraphicsService graphicsService,
    IInputService inputService,
    IAudioService audioService,
    InterfaceImages interfaceImages,
    GameDialogueValues values,
    SkitStage skitStage) : ScreenLayer
{
    #region Constants

    // a --- closes the window this many updates (60 is a second)
    private const int BeatUpdates = 24;

    // a held arrow repeats after this many updates, then every few
    private const int RepeatDelay = 18;

    private const int RepeatRate = 5;

    // holding Shift types this much faster and moves on from a finished box after a few updates
    private const double FastForward = 6;

    private const int FastAdvance = 6;

    // the voice plays every few letters
    private const int VoiceEvery = 3;

    // {auto}: the box moves on after a moment and a little more for each letter
    private const int AutoBase = 90;

    private const int AutoPerLetter = 2;

    // an option row is about this tall, the options panel shows as many as fit above the window
    private const double OptionRow = 52;

    private const int ItemRowsShown = 6;

    // the backlog: the key that opens and closes it, how many lines it keeps and how many it shows at a time
    private const VirtualKey BacklogKey = VirtualKey.L;

    private const int BacklogKept = 80;

    private const int BacklogShown = 10;

    #endregion

    #region Fields

    private readonly DispatcherQueue _dispatcher = DispatcherQueue.GetForCurrentThread();
    private readonly Random _random = new();

    // ui thread only: busts and icons, loaded once
    private readonly DialoguePictures _pictures = new(graphicsService, interfaceImages);
    private readonly DialogueSides _sides = new();

    // bumped when the window closes, so a picture still loading for it doesn't open it again
    private int _session;

    private Phase _phase = Phase.Closed;
    private PageRun? _owner;
    private DialogueAction? _action;
    private DialogueScript? _script;
    private DialoguePalette _palette = DialoguePalette.From(new GameLibrary.Models.GameData.GameSettings());
    private int _boxIndex;
    private bool _auto;

    // the block belongs to the playing skit: its busts are on the skit stage
    private bool _skit;

    // the page typing now
    private List<DialoguePage> _pages = [];
    private int _pageIndex;
    private DialoguePage _page = new();
    private DialogueTextModel? _text;
    private string _letters = string.Empty;
    private double[] _speeds = [];
    private double _typed;
    private int _shown;
    private int _markIndex;
    private int _pauseUpdates;
    private bool _waitingKey;
    private int _counter;

    // the speaker of the box showing, so the one answering a question stands across from them
    private Guid? _speakerGuid;
    private bool _speakerOnRight;
    private bool _speakerHasBust;

    // who's talking as written and their database actor, for a {face:...} in the line, and the name and bust showing now
    private DialogueSpeaker? _line;
    private Fighter? _lineActor;
    private volatile Speaker? _showing;
    private string? _voice;
    private int _voiceLetters;

    // keys: a press counts when it goes down
    private bool _confirmWasDown;
    private bool _cancelWasDown;
    private Direction? _lastDirection;
    private int _repeatUpdates;
    private readonly HashSet<VirtualKey> _keysDown = [];

    // the backlog: every box shown and every answer, the newest last; open while the player reads it
    private readonly List<LogLine> _log = [];
    private bool _backlogOpen;
    private bool _backlogWasDown;
    private int _backlogEnd;

    // the question
    private DialogueQuestion? _question;
    private List<(DialogueOption Option, bool Greyed, DialogueTextModel Text)> _options = [];
    private int _cursor;
    private int _top;
    private int[] _digits = [];
    private string _entered = string.Empty;
    private List<(int Id, string Name, int Count, GameIcon Icon)> _items = [];

    #endregion

    #region Properties

    public override bool PausesGame => false;

    // what the view shows, changed on the ui thread only
    public DialogueBoxModel Box { get; } = new();

    // the recent lines, shown over everything while the window waits
    public DialogueBacklogModel Backlog { get; } = new();

    #endregion

    #region Methods

    /// <summary>Whether this page can talk now: the window is free, or already its own.</summary>
    public bool CanPlay(PageRun run) => _owner is null || _owner == run;

    /// <summary>Whether this page's block is still playing (the window may stay open a moment after).</summary>
    public bool IsPlaying(PageRun run) => _owner == run;

    /// <summary>Whether the window is on screen (game loop): speech bubbles hide and wait while it is.</summary>
    public bool IsShowing => _phase != Phase.Closed;

    /// <summary>Whether the player is answering a question (game loop): a skit isn't skipped in the middle of one.</summary>
    public bool IsAsking => _phase == Phase.Asking;

    /// <summary>Starts a block. False when it has nothing to show, and the page just carries on.</summary>
    public bool Play(PageRun run, DialogueAction action)
    {
        if (!CanPlay(run)) return false;

        var script = DialogueParser.Parse(action.Script);
        if (script.Boxes.Count == 0 && script.Question is null) return false;

        // a window that's still open from the block before carries on, a new one starts fresh
        if (_phase == Phase.Closed)
        {
            _sides.Reset();

            // the key that started the talk is still down, it mustn't skip the first box
            _confirmWasDown = true;
            _cancelWasDown = true;
        }

        _owner = run;
        _action = action;
        _script = script;
        _boxIndex = -1;
        _question = null;
        _palette = DialoguePalette.From(gameDataService.GameSettings);
        _skit = skitStage.Owns(run);

        var palette = _palette;
        var gameWidth = gameDataService.GameWidth;
        var position = _skit ? DialoguePosition.Bottom : action.Position;
        var background = Background;
        Ui(_ =>
        {
            Box.Position = position;
            Box.Background = background;
            Box.GameWidth = gameWidth;
            Box.NameBrush = new SolidColorBrush(palette.Highlight);
            Box.ClearAsk();
        });

        NextBox();
        return true;
    }

    /// <summary>
    /// A block that isn't shown (its skit was skipped): its question takes the answer the cursor would have started
    /// on, the default option or the first one shown, so what follows still runs as if it had been asked.
    /// </summary>
    public void Skipped(DialogueAction action)
    {
        if (DialogueParser.Parse(action.Script).Question is not { Variable: { Length: > 0 } variable } question) return;

        gameStateService.Variables[variable] = question.Kind switch
        {
            DialogueQuestionKind.Choose => SkippedChoice(question),
            DialogueQuestionKind.Text => StartingText(question),
            _ => "0"
        };
    }

    /// <summary>Closes the window at once (the page that was talking is gone, such as after leaving the map).</summary>
    public void Stop()
    {
        _owner = null;
        if (_phase != Phase.Closed) Close();
    }

    public override void Update(GameCamera camera)
    {
        if (_phase == Phase.Closed) return;

        var keys = ReadKeys();
        if (Backlogged(keys)) return;

        switch (_phase)
        {
            // nothing followed straight after the block: the window closes
            case Phase.Lingering:
                Close();
                break;
            case Phase.Beat:
                if (--_counter > 0) break;
                if (_script is { } script && _boxIndex < script.Boxes.Count) ShowBox(script.Boxes[_boxIndex]);
                break;
            case Phase.Typing:
                Type(keys);
                break;
            case Phase.Shown:
                WaitForKey(keys);
                break;
            case Phase.Asking:
                Ask(keys);
                break;
        }
    }

    #endregion

    #region Boxes

    private void NextBox()
    {
        if (_script is not { } script) return;

        _boxIndex++;
        if (_boxIndex >= script.Boxes.Count)
        {
            if (script.Question is { } question && _question is null) StartQuestion(question, script.Boxes.Count == 0);
            else Finish();
            return;
        }

        var box = script.Boxes[_boxIndex];
        if (box.BeatBefore)
        {
            _phase = Phase.Beat;
            _counter = BeatUpdates;
            Ui(_ => Box.IsOpen = false);
            return;
        }

        ShowBox(box);
    }

    private void ShowBox(DialogueBox box)
    {
        var speaker = box.Speaker;
        var actor = speaker is null ? null : values.Speaker(speaker);
        var database = actor is null ? null : gameDataService.Actors.FirstOrDefault(x => x.Guid == actor.Guid);
        var name = speaker is null ? null : actor?.Name ?? speaker.Name;
        var bust = speaker is null ? null : BustOf(speaker, database);
        var onRight = speaker is not null && _sides.Next(speaker, actor?.Guid.ToString() ?? speaker.Name, _action?.FaceSide ?? DialogueFaceSide.Left);

        _voice = database?.VoiceSfx;
        _auto = box.Auto || _skit;
        _speakerGuid = actor?.Guid;
        _speakerOnRight = onRight;
        _line = speaker;
        _lineActor = database;

        // in a skit the speaker's bust is on the stage, lit, and the window shows only the name
        if (_skit) skitStage.Speak(speaker is null ? null : actor?.Guid, bust);
        var windowBust = _skit ? null : bust;
        _speakerHasBust = windowBust is not null;

        var (pieces, marks) = DialogueLayout.Resolve(box.Runs, values);
        Log(new LogLine(name, bust, pieces, false));
        _pages = DialogueLayout.Paginate(pieces, marks, DialogueBoxModel.TextWidthFor(Background, gameDataService.GameWidth));
        _pageIndex = 0;
        StartPage(new Speaker(name, windowBust, onRight));
    }

    private DialogueBust? BustOf(DialogueSpeaker speaker, Fighter? database)
    {
        var pageFace = _owner?.Page.Modules.OfType<FaceModule>().FirstOrDefault();
        return DialogueBust.For(speaker, database, locationService.GameDirectory, pageFace?.FaceName, pageFace?.FaceIndex);
    }

    // {face:...}: the speaker's face changes while the line types
    private void ChangeFace(string face)
    {
        if (_line is not { } line || _showing is not { } showing) return;

        var bust = BustOf(line.WithFace(face), _lineActor);
        if (_skit)
        {
            skitStage.Speak(_speakerGuid, bust);
            return;
        }

        _speakerHasBust = bust is not null;
        _showing = showing with { Bust = bust };
        UiAsync(async session =>
        {
            if (session != Volatile.Read(ref _session) || _showing is not { } now) return;
            await _pictures.ShowSpeaker(Box, now.Name, now.Bust, now.OnRight);
        });
    }

    // the first page of a box also changes the speaker, so the name, the bust and the text show together
    private void StartPage(Speaker? speaker)
    {
        if (speaker is not null) _showing = speaker;
        _page = _pages[_pageIndex];
        _text = new DialogueTextModel(_page.Pieces, _palette) { Revealed = 0 };
        _letters = string.Concat(_page.Pieces.Select(x => x.Icon is null ? x.Text : "￼"));
        _speeds = [.. _page.Pieces.SelectMany(x => Enumerable.Repeat(SpeedOf(x.Style.Speed), x.Length))];
        _typed = 0;
        _shown = 0;
        _markIndex = 0;
        _pauseUpdates = 0;
        _waitingKey = false;
        _voiceLetters = 0;
        _counter = 0;
        _phase = Phase.Typing;

        // no typing at all: the page shows at once
        if (gameDataService.GameSettings.TextSpeed <= 0)
        {
            _shown = _page.Length;
            _text.Revealed = _shown;
        }

        var text = _text;
        UiAsync(async session =>
        {
            await _pictures.LoadIcons(text);

            // the bust as it is by now, a {face:...} may have changed it while the icons loaded
            if (speaker is not null && _showing is { } now) await _pictures.ShowSpeaker(Box, now.Name, now.Bust, now.OnRight);
            if (session != Volatile.Read(ref _session)) return;

            Box.Text = text;
            Box.ShowArrow = false;
            Box.IsOpen = true;
            IsOpen = true;
        });
    }

    private void Type(Keys keys)
    {
        var confirm = keys.Confirm;

        // {wait}: the key carries on typing, it doesn't also skip ahead
        if (_waitingKey)
        {
            if (!confirm) return;
            _waitingKey = false;
            _markIndex++;
            confirm = false;
        }

        var speed = gameDataService.GameSettings.TextSpeed;
        var skip = confirm || keys.Fast || speed <= 0;
        var marks = _page.Marks;
        var length = _page.Length;

        // Enter shows the rest of the page at once (up to a {wait}), otherwise the letters come at the text speed
        int target;
        if (confirm || speed <= 0)
        {
            target = length;
            _pauseUpdates = 0;
        }
        else
        {
            if (_pauseUpdates > 0)
            {
                _pauseUpdates--;
                return;
            }

            var letter = Math.Min(_shown, _speeds.Length - 1);
            var factor = (letter >= 0 ? _speeds[letter] : 1) * (keys.Fast ? FastForward : 1);
            _typed += speed * gameDataService.FrameRate / 1000.0 * factor;
            target = Math.Min(length, (int) _typed);
        }

        var before = _shown;
        while (true)
        {
            if (_markIndex < marks.Count && marks[_markIndex].At <= _shown)
            {
                var mark = marks[_markIndex];
                if (mark.Kind == DialogueRunKind.Wait)
                {
                    _waitingKey = true;
                    break;
                }

                _markIndex++;

                // a face changes even when the typing is skipped, so the line ends on the right one
                if (mark.Kind == DialogueRunKind.Face)
                {
                    if (mark.Face is { } face) ChangeFace(face);
                    continue;
                }

                if (skip) continue;
                _pauseUpdates = gameDataService.Updates((int) (mark.Seconds * 1000));
                if (_pauseUpdates > 0) break;
                continue;
            }

            if (_shown >= target) break;
            _shown++;
            if (!skip) Voice(_letters[_shown - 1]);
        }

        if (_typed < _shown || skip || _pauseUpdates > 0) _typed = _shown;
        if (_shown != before)
        {
            var text = _text;
            var shown = _shown;
            Ui(_ => text?.Revealed = shown);
        }

        if (_shown >= length && !_waitingKey && _markIndex >= marks.Count) PageDone();
    }

    private void PageDone()
    {
        var lastPage = _pageIndex == _pages.Count - 1;
        if (lastPage && _script is { } script && _boxIndex == script.Boxes.Count - 1 && script.Question is { } question)
        {
            StartQuestion(question, false);
            return;
        }

        _phase = Phase.Shown;
        _counter = 0;
        if (!(_auto && (lastPage || _skit))) Ui(_ => Box.ShowArrow = true);
    }

    private void WaitForKey(Keys keys)
    {
        _counter++;
        var lastPage = _pageIndex == _pages.Count - 1;
        var auto = _auto && (lastPage || _skit) && _counter >= AutoBase + (AutoPerLetter * _page.Length);
        var fast = keys.Fast && _counter >= FastAdvance;
        if (!(keys.Confirm || auto || fast)) return;

        Ui(_ => Box.ShowArrow = false);
        if (_pageIndex + 1 < _pages.Count)
        {
            _pageIndex++;
            StartPage(null);
        }
        else
        {
            NextBox();
        }
    }

    // the block is done: the window stays up for one update in case another block follows straight away
    private void Finish()
    {
        _phase = Phase.Lingering;
        _owner = null;
        _question = null;
        Ui(_ =>
        {
            Box.ClearAsk();
            Box.ShowArrow = false;
        });
    }

    private void Close()
    {
        _phase = Phase.Closed;
        _backlogOpen = false;
        _script = null;
        _action = null;
        _question = null;
        _skit = false;
        Interlocked.Increment(ref _session);
        Ui(_ =>
        {
            Box.IsOpen = false;
            Box.Text = null;
            Box.Name = null;
            Box.ShowArrow = false;
            Box.ClearAsk();
            Box.SetBust(null, Rect.Empty, 0, 0);
            Backlog.IsOpen = false;
            IsOpen = false;
        });
    }

    #endregion

    #region Backlog

    // the backlog key opens it while the window waits on the player (not while they type an answer, where L is a
    // letter); while it's open it takes every key and the window stands still behind it
    private bool Backlogged(Keys keys)
    {
        var down = inputService.IsDown(BacklogKey);
        var pressed = down && !_backlogWasDown;
        _backlogWasDown = down;

        if (!_backlogOpen)
        {
            var typing = _phase == Phase.Asking && _question?.Kind is DialogueQuestionKind.Text;
            if (!pressed || typing || _phase is not (Phase.Typing or Phase.Shown or Phase.Asking)) return false;

            _backlogOpen = true;
            _backlogEnd = _log.Count;
            ShowBacklog();
            return true;
        }

        if (pressed || keys.Cancel || keys.Confirm)
        {
            _backlogOpen = false;
            Ui(_ => Backlog.IsOpen = false);
            return true;
        }

        // Up goes back a line, Down comes forward; the newest line can't scroll off the bottom
        var end = _backlogEnd;
        if (keys.Up) end = Math.Max(Math.Min(1, _log.Count), end - 1);
        if (keys.Down) end = Math.Min(_log.Count, end + 1);
        if (end != _backlogEnd)
        {
            _backlogEnd = end;
            ShowBacklog();
        }

        return true;
    }

    private void ShowBacklog()
    {
        var start = Math.Max(0, _backlogEnd - BacklogShown);
        var lines = _log.Skip(start).Take(_backlogEnd - start).Reverse().ToArray();
        var above = start > 0;
        var below = _backlogEnd < _log.Count;
        var palette = _palette;
        UiAsync(async session =>
        {
            if (session != Volatile.Read(ref _session)) return;

            List<(DialogueBacklogEntry Entry, LogLine Line)> entries = [];
            var nameBrush = new SolidColorBrush(palette.Highlight);
            foreach (var line in lines)
            {
                var text = new DialogueTextModel(line.Pieces, palette);
                await _pictures.LoadIcons(text);
                entries.Add((new DialogueBacklogEntry(line.Name, text, line.Answer, nameBrush), line));
            }

            if (session != Volatile.Read(ref _session)) return;
            Backlog.Entries.Clear();
            foreach (var (entry, _) in entries) Backlog.Entries.Add(entry);
            Backlog.MoreAbove = above;
            Backlog.MoreBelow = below;
            Backlog.IsEmpty = entries.Count == 0;
            Backlog.IsOpen = true;

            foreach (var (entry, line) in entries) await _pictures.ShowFace(entry, line.Bust);
        });
    }

    private void Log(LogLine line)
    {
        _log.Add(line);
        if (_log.Count > BacklogKept) _log.RemoveAt(0);
    }

    // the player's answer, said by whoever answered (the party leader unless the question names someone)
    private void LogAnswer(IReadOnlyList<DialoguePiece> pieces)
    {
        string? name = null;
        DialogueBust? bust = null;
        if (_question is { } question && values.Chooser(question) is { } chooser)
        {
            name = values.NameOf(chooser.Actor);
            bust = DialogueBust.For(chooser.Speaker, chooser.Database, locationService.GameDirectory, null, null);
        }

        Log(new LogLine(name, bust, pieces, true));
    }

    private void LogAnswer(string text)
    {
        if (text.Length > 0) LogAnswer([new DialoguePiece(text, default)]);
    }

    #endregion

    #region Question

    private void StartQuestion(DialogueQuestion question, bool noText)
    {
        _question = question;
        _phase = Phase.Asking;
        _cursor = 0;
        _top = 0;

        // a question with no lines before it still shows the window, empty
        if (noText)
        {
            Ui(_ =>
            {
                Box.Text = null;
                Box.Name = null;
                Box.SetBust(null, Rect.Empty, 0, 0);
                Box.IsOpen = true;
                IsOpen = true;
            });
        }

        Ui(_ => Box.ShowArrow = false);
        ShowChooser(question, noText);
        switch (question.Kind)
        {
            case DialogueQuestionKind.Choose:
                StartChoose(question);
                break;
            case DialogueQuestionKind.Number:
                _digits = new int[question.Digits];
                ShowNumber();
                break;
            case DialogueQuestionKind.Text:
                _entered = string.Concat(DialogueLayout.Resolve(question.StartsWith, values).Pieces.Select(x => x.Text));
                if (_entered.Length > question.Letters) _entered = _entered[..question.Letters];
                ShowText();
                break;
            case DialogueQuestionKind.Item:
                StartItems(question);
                break;
        }
    }

    private void Ask(Keys keys)
    {
        if (_question is not { } question) return;

        switch (question.Kind)
        {
            case DialogueQuestionKind.Choose:
                if (keys.Up || keys.Down)
                {
                    _cursor = (_cursor + (keys.Up ? -1 : 1) + _options.Count) % _options.Count;
                    Play(gameDataService.GameSettings.CursorSfx);
                    ShowOptions();
                }
                else if (keys.Confirm && !_options[_cursor].Greyed)
                {
                    LogAnswer(_options[_cursor].Text.Pieces);
                    Answer(_options[_cursor].Option.Number.ToString());
                }
                else if (keys.Cancel && question.CanCancel)
                {
                    Answer("0");
                }

                break;

            case DialogueQuestionKind.Number:
                if (keys.Left || keys.Right)
                {
                    _cursor = Math.Clamp(_cursor + (keys.Left ? -1 : 1), 0, _digits.Length - 1);
                    Play(gameDataService.GameSettings.CursorSfx);
                    ShowNumber();
                }
                else if (keys.Up || keys.Down)
                {
                    _digits[_cursor] = (_digits[_cursor] + (keys.Up ? 1 : 9)) % 10;
                    Play(gameDataService.GameSettings.CursorSfx);
                    ShowNumber();
                }
                else if (keys.Typed is { } typed && char.IsDigit(typed))
                {
                    _digits[_cursor] = typed - '0';
                    _cursor = Math.Min(_cursor + 1, _digits.Length - 1);
                    ShowNumber();
                }
                else if (keys.Confirm)
                {
                    LogAnswer(long.Parse(string.Concat(_digits)).ToString());
                    Answer(long.Parse(string.Concat(_digits)).ToString());
                }
                else if (keys.Cancel && question.CanCancel)
                {
                    Answer("0");
                }

                break;

            case DialogueQuestionKind.Text:
                if (keys.Backspace && _entered.Length > 0)
                {
                    _entered = _entered[..^1];
                    ShowText();
                }
                else if (keys.Typed is { } typed && _entered.Length < question.Letters)
                {
                    _entered += typed;
                    ShowText();
                }
                else if (keys.Confirm)
                {
                    LogAnswer(_entered.Trim());
                    Answer(_entered.Trim());
                }
                else if (keys.Cancel && question.CanCancel)
                {
                    Answer(string.Empty);
                }

                break;

            case DialogueQuestionKind.Item:
                if ((keys.Up || keys.Down) && _items.Count > 0)
                {
                    _cursor = (_cursor + (keys.Up ? -1 : 1) + _items.Count) % _items.Count;
                    Play(gameDataService.GameSettings.CursorSfx);
                    ShowItems();
                }
                else if (keys.Confirm)
                {
                    if (_items.Count > 0) LogAnswer(_items[_cursor].Name);
                    Answer(_items.Count > 0 ? _items[_cursor].Id.ToString() : "0");
                }
                else if (keys.Cancel && question.CanCancel)
                {
                    Answer("0");
                }

                break;
        }
    }

    // the answer goes into the question's variable, and the page carries on
    // the one answering stands across from the last speaker; when they said the last line themselves, one bust is enough
    private void ShowChooser(DialogueQuestion question, bool noText)
    {
        // in a skit everyone already stands on the stage
        if (_skit) return;

        var spoke = !noText && _speakerHasBust;
        if (values.Chooser(question) is not { } chooser || (!noText && chooser.Actor.Guid == _speakerGuid)) return;
        var (_, database, speaker) = chooser;

        var bust = DialogueBust.For(speaker, database, locationService.GameDirectory, null, null);
        var onRight = spoke ? !_speakerOnRight : _action?.FaceSide == DialogueFaceSide.Right;
        UiAsync(async session =>
        {
            if (session != Volatile.Read(ref _session)) return;
            await _pictures.ShowChooser(Box, bust, onRight);
        });
    }

    private void Answer(string value)
    {
        if (_question?.Variable is { Length: > 0 } variable) gameStateService.Variables[variable] = value;
        Play(gameDataService.GameSettings.ConfirmSfx);
        Finish();
    }

    // the text a Text question starts with, cut to its length
    private string StartingText(DialogueQuestion question)
    {
        var text = string.Concat(DialogueLayout.Resolve(question.StartsWith, values).Pieces.Select(x => x.Text));
        return text.Length > question.Letters ? text[..question.Letters] : text;
    }

    // the default option, or the first one shown; 0 when none shows
    private string SkippedChoice(DialogueQuestion question)
    {
        var shown = question.Options.Where(x => x.Condition is not { } condition || DialogueValues.Test(condition, values)).ToList();
        return (shown.FirstOrDefault(x => x.IsDefault) ?? shown.FirstOrDefault())?.Number.ToString() ?? "0";
    }

    // options whose {if} fails are hidden, or shown greyed with "grey"; numbers stay as written
    private void StartChoose(DialogueQuestion question)
    {
        _options = [];
        foreach (var option in question.Options)
        {
            var passes = option.Condition is not { } condition || DialogueValues.Test(condition, values);
            if (!passes && !option.Grey) continue;

            var pieces = DialogueLayout.Resolve(option.Runs, values).Pieces;
            _options.Add((option, !passes, new DialogueTextModel(pieces, passes ? _palette : _palette.Greyed())));
        }

        if (_options.Count == 0)
        {
            Answer("0");
            return;
        }

        var start = _options.FindIndex(x => x.Option.IsDefault && !x.Greyed);
        _cursor = start >= 0 ? start : Math.Max(0, _options.FindIndex(x => !x.Greyed));
        ShowOptions();
    }

    private void ShowOptions()
    {
        // as many as fit between the window and the top of the screen, scrolling with the cursor
        var room = gameDataService.GameHeight - DialogueBoxModel.WindowHeight - DialogueBoxModel.EdgeBottom - 60;
        var fit = Math.Max(1, (int) (room / OptionRow));
        _top = Math.Clamp(_top, Math.Max(0, _cursor - fit + 1), _cursor);

        var shown = _options.Skip(_top).Take(fit).Select((x, i) => (x.Text, x.Greyed, Selected: _top + i == _cursor)).ToArray();
        var above = _top > 0;
        var below = _top + fit < _options.Count;
        UiAsync(async session =>
        {
            foreach (var (text, _, _) in shown) await _pictures.LoadIcons(text);

            if (session != Volatile.Read(ref _session)) return;
            Box.Options.Clear();
            foreach (var (text, greyed, selected) in shown) Box.Options.Add(new DialogueOptionRow(text, greyed) { IsSelected = selected });
            Box.MoreAbove = above;
            Box.MoreBelow = below;
            Box.IsChoosing = true;
        });
    }

    private void ShowNumber()
    {
        var digits = _digits.ToArray();
        var cursor = _cursor;
        Ui(_ =>
        {
            Box.Digits.Clear();
            for (var i = 0; i < digits.Length; i++) Box.Digits.Add(new DialogueDigitRow { Value = digits[i], IsSelected = i == cursor });
            Box.IsNumber = true;
        });
    }

    private void ShowText()
    {
        var text = _entered;
        var letters = _question?.Letters ?? 0;
        Ui(_ =>
        {
            Box.EnteredText = text;
            Box.EnteredCount = $"{text.Length} / {letters}";
            Box.IsTextEntry = true;
        });
    }

    // what the party carries, of the kinds the question lists
    private void StartItems(DialogueQuestion question)
    {
        IEnumerable<BaseModel> kinds = question.ItemFilter switch
        {
            DialogueItemFilter.Consumables => gameDataService.Consumables,
            DialogueItemFilter.Ingredients => gameDataService.Ingredients,
            DialogueItemFilter.Materials => gameDataService.Materials,
            DialogueItemFilter.Equipment => gameDataService.Equipment,
            _ => values.AllItems()
        };

        _items = [.. kinds
            .Select(x => (Item: x, Count: gameStateService.Items.GetValueOrDefault(x.Guid)))
            .Where(x => x.Count > 0)
            .OrderBy(x => x.Item.Id)
            .Select(x => (x.Item.Id, x.Item.Name, x.Count, x.Item.Icon))];
        ShowItems();
    }

    private void ShowItems()
    {
        _top = Math.Clamp(_top, Math.Max(0, _cursor - ItemRowsShown + 1), _cursor);
        var shown = _items.Skip(_top).Take(ItemRowsShown).Select((x, i) => (x.Name, x.Count, x.Icon, Selected: _top + i == _cursor)).ToArray();
        var above = _top > 0;
        var below = _top + ItemRowsShown < _items.Count;
        var empty = _items.Count == 0;
        UiAsync(async session =>
        {
            var icons = await _pictures.Icons(shown.Select(x => x.Icon).Where(x => !x.IsNone));
            if (session != Volatile.Read(ref _session)) return;

            Box.Items.Clear();
            foreach (var (name, count, icon, selected) in shown)
            {
                DialogueItemRow row = new(name, count) { IsSelected = selected };
                row.SetIcon(icons.GetValueOrDefault(icon));
                Box.Items.Add(row);
            }

            Box.MoreAbove = above;
            Box.MoreBelow = below;
            Box.HasNoItems = empty;
            Box.IsItem = true;
        });
    }

    #endregion

    #region Speakers

    // a skit's blocks always use the dim strip, whatever their own background
    private DialogueBackground Background => _skit ? DialogueBackground.Dim : _action?.Background ?? DialogueBackground.Window;

    private void Voice(char letter)
    {
        if (_voice is not { Length: > 0 } voice || char.IsWhiteSpace(letter) || ++_voiceLetters % VoiceEvery != 1) return;

        var settings = gameDataService.GameSettings;
        audioService.PlaySfx(voice, settings.DefaultVolume, settings.DefaultPitch * (0.95 + (_random.NextDouble() * 0.1)));
    }

    private void Play(AudioFile? sound)
    {
        if (sound is { Name: { Length: > 0 } name }) audioService.PlaySfx(name, sound.Volume, sound.Pitch);
    }

    private static double SpeedOf(DialogueTextSpeed speed) => speed switch
    {
        DialogueTextSpeed.Slow => 0.5,
        DialogueTextSpeed.Fast => 2,
        _ => 1
    };

    #endregion

    #region Ui Thread

    private void Ui(Action<int> action)
    {
        var session = _session;
        _dispatcher.TryEnqueue(() => action(session));
    }

    private void UiAsync(Func<int, Task> action)
    {
        var session = _session;
        _dispatcher.TryEnqueue(() => action(session).Forget());
    }

    #endregion

    #region Keys

    private Keys ReadKeys()
    {
        var typing = _phase == Phase.Asking && _question?.Kind is DialogueQuestionKind.Text or DialogueQuestionKind.Number;

        // Space types a space in a Text question, Enter always confirms
        var confirmDown = inputService.Enter || (inputService.IsDown(VirtualKey.Space) && _question?.Kind != DialogueQuestionKind.Text);
        var confirm = confirmDown && !_confirmWasDown;
        _confirmWasDown = confirmDown;

        var cancelDown = inputService.Escape;
        var cancel = cancelDown && !_cancelWasDown;
        _cancelWasDown = cancelDown;

        // an arrow moves once when pressed, then repeats while it's held
        var direction = inputService.Direction;
        var moved = false;
        if (direction != _lastDirection)
        {
            _lastDirection = direction;
            _repeatUpdates = 0;
            moved = direction is not null;
        }
        else if (direction is not null)
        {
            _repeatUpdates++;
            moved = _repeatUpdates >= RepeatDelay && (_repeatUpdates - RepeatDelay) % RepeatRate == 0;
        }

        // letters and digits typed into a Text or Number question
        char? typed = null;
        var backspace = false;
        if (typing)
        {
            foreach (var key in TypingKeys)
            {
                var down = inputService.IsDown(key);
                var pressed = down && _keysDown.Add(key);
                if (!down) _keysDown.Remove(key);
                if (!pressed) continue;

                if (key == VirtualKey.Back) backspace = true;
                else typed ??= Letter(key, inputService.Shift);
            }
        }
        else
        {
            _keysDown.Clear();
        }

        return new Keys(
            confirm,
            cancel,
            inputService.Shift && !typing,
            moved && direction == Direction.Up,
            moved && direction == Direction.Down,
            moved && direction == Direction.Left,
            moved && direction == Direction.Right,
            typed,
            backspace);
    }

    private static readonly VirtualKey[] TypingKeys =
    [
        .. Enumerable.Range((int) VirtualKey.A, 26).Select(x => (VirtualKey) x),
        .. Enumerable.Range((int) VirtualKey.Number0, 10).Select(x => (VirtualKey) x),
        VirtualKey.Space,
        VirtualKey.Back
    ];

    private static char? Letter(VirtualKey key, bool shift) => key switch
    {
        >= VirtualKey.A and <= VirtualKey.Z => (char) (shift ? 'A' + (key - VirtualKey.A) : 'a' + (key - VirtualKey.A)),
        >= VirtualKey.Number0 and <= VirtualKey.Number9 => (char) ('0' + (key - VirtualKey.Number0)),
        VirtualKey.Space => ' ',
        _ => null
    };

    #endregion

    #region Types

    private enum Phase
    {
        Closed,
        Typing,
        Shown,
        Asking,
        Beat,
        Lingering
    }

    private readonly record struct Keys(bool Confirm, bool Cancel, bool Fast, bool Up, bool Down, bool Left, bool Right, char? Typed, bool Backspace);

    private sealed record Speaker(string? Name, DialogueBust? Bust, bool OnRight);

    private sealed record LogLine(string? Name, DialogueBust? Bust, IReadOnlyList<DialoguePiece> Pieces, bool Answer);

    #endregion
}
