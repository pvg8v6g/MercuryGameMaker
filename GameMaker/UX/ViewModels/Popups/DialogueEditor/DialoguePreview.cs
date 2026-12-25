using GameLibrary.Dialogue;
using GameLibrary.Enumerations;
using GameLibrary.Models;
using GameLibrary.Models.Modules;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Graphics;
using GameLibrary.Services.Location;
using GameLibrary.Utilities;
using MercuryLibrary.WinUI3Components;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace GameMaker.UX.ViewModels.Popups.DialogueEditor;

/// <summary>
/// The Dialogue editor's live preview (DialogueSystem.md 8.12): the game's own dialogue box showing the box the cursor
/// is in, with its text already typed. Enter (or a click) steps on through the pages and boxes like the game, and the
/// question at the end can be answered with the keys; the answer goes into the test values.
/// </summary>
public class DialoguePreview(
    IGameDataService gameDataService,
    IGraphicsService graphicsService,
    ILocationService locationService,
    EditorDialogueValues values,
    DialogueTestValues test) : PropertyChangedUpdater
{
    #region Constants

    // the game's size is only known once the game window opens (it follows the screen), so the preview shows the
    // 1280 x 720 view the dialogue window is designed for
    private const double ViewWidth = 1280;

    private const double ViewHeight = 720;

    private const int ItemRowsShown = 6;

    private const double OptionRow = 52;

    #endregion

    #region Fields

    private readonly DialoguePictures _pictures = new(graphicsService, new InterfaceImages(graphicsService, locationService));

    private DialogueScript _script = new();
    private DialogueFaceSide _faceSide;
    private Page? _page;
    private DialoguePalette _palette = DialoguePalette.From(gameDataService.GameSettings);

    // where the preview is: a box and its page, or the question
    private int _boxIndex;
    private int _pageIndex;
    private bool _asking;
    private List<DialoguePage> _pages = [];

    // a page with {face:...} in it shows in steps, one for each face; the last step is the whole page
    private const int WholePage = int.MaxValue;
    private int _step = WholePage;

    // the question
    private List<(DialogueOption Option, bool Greyed, DialogueTextModel Text)> _options = [];
    private List<(int Id, string Name, GameIcon Icon)> _items = [];
    private int _cursor;
    private int _top;
    private int[] _digits = [];
    private string _entered = string.Empty;

    // bumped on each draw, so a picture still loading for an older one doesn't land
    private int _session;

    // the question was just answered: the note stays until Enter starts the block again
    private string? _answer;

    #endregion

    #region Properties

    public DialogueBoxModel Box { get; } = new() { GameWidth = ViewWidth };

    // a Bubble block shows its lines as the game's speech bubbles over a stand-in speaker
    public DialogueBubblesModel Bubbles { get; } = new();

    public bool IsBubble
    {
        get;
        set => SetField(ref field, value);
    }

    // the stand-in speaker: a character's size (48 x 96 at the game's 1.5 scale) in the middle of the view
    public double SpeakerX => (ViewWidth - SpeakerWidth) / 2;

    public double SpeakerY => 330;

    public double SpeakerWidth => 72;

    public double SpeakerHeight => 144;

    public Microsoft.UI.Xaml.Thickness SpeakerMargin => new(SpeakerX, SpeakerY, 0, 0);

    public double GameWidth => ViewWidth;

    public double GameHeight => ViewHeight;

    // the Conversation preview plays blocks one after another: at the end of a block (or once its question is answered)
    // the preview says so with Finished instead of starting the block again
    public bool Plays { get; init; }

    // where the preview is in the block, under the picture
    public string Status
    {
        get;
        private set => SetField(ref field, value);
    } = string.Empty;

    #endregion

    #region Events

    /// <summary>A played block reached its end (see <see cref="Plays"/>).</summary>
    public event Action? Finished;

    #endregion

    #region Methods

    /// <summary>Clears the picture, with a note under it, when nothing is being shown.</summary>
    public void Hide(string status)
    {
        ++_session;
        _script = new DialogueScript();
        _asking = false;
        _answer = null;
        Box.ClearAsk();
        Box.IsOpen = false;
        Bubbles.Bubbles.Clear();
        Status = status;
    }

    /// <summary>Shows the box holding the line (counting from 1), or the question when the line is in it.</summary>
    public void ShowLine(DialogueScript script, DialoguePosition position, DialogueBackground background, DialogueFaceSide faceSide, Page? page, int line)
    {
        Use(script, position, background, faceSide, page);

        if (_script.Question is { } question && (line >= question.Line || _script.Boxes.Count == 0))
        {
            StartQuestion();
            return;
        }

        _answer = null;
        var index = script.Boxes.FindLastIndex(x => x.Line <= line);
        _boxIndex = Math.Max(0, index);
        _pageIndex = 0;
        _step = Plays ? 0 : WholePage;
        _asking = false;
        Draw();
    }

    /// <summary>Draws the same place again with a changed script or test values.</summary>
    public void Refresh(DialogueScript script, DialoguePosition position, DialogueBackground background, DialogueFaceSide faceSide, Page? page)
    {
        Use(script, position, background, faceSide, page);
        if (_asking && _script.Question is not null)
        {
            StartQuestion(keepCursor: true);
            return;
        }

        _asking = false;
        if (!Plays) _step = WholePage;
        _boxIndex = Math.Clamp(_boxIndex, 0, Math.Max(0, script.Boxes.Count - 1));
        Draw();
    }

    /// <summary>Enter or a click: the next face in the page, the next page, the next box, the question, then back to the start.</summary>
    public void Advance()
    {
        if (_answer is not null)
        {
            _answer = null;
            _boxIndex = 0;
            _pageIndex = 0;
            _step = 0;
            Draw();
            return;
        }

        if (_asking)
        {
            Confirm();
            return;
        }

        if (_step < FaceStops().Count)
        {
            _step++;
            Draw();
            return;
        }

        if (_pageIndex + 1 < _pages.Count)
        {
            _pageIndex++;
            _step = 0;
            Draw();
            return;
        }

        if (_boxIndex + 1 < _script.Boxes.Count)
        {
            _boxIndex++;
            _pageIndex = 0;
            _step = 0;
            Draw();
            return;
        }

        if (_script.Question is not null)
        {
            StartQuestion();
            return;
        }

        if (Plays)
        {
            Finished?.Invoke();
            return;
        }

        _boxIndex = 0;
        _pageIndex = 0;
        _step = 0;
        Draw();
    }

    /// <summary>The keys the game's question panels take: arrows, Escape, Backspace, letters and digits.</summary>
    public void Key(VirtualKey key, bool shift)
    {
        if (!_asking || _script.Question is not { } question)
        {
            if (key is VirtualKey.Enter or VirtualKey.Space) Advance();
            return;
        }

        switch (question.Kind)
        {
            case DialogueQuestionKind.Choose when key is VirtualKey.Up or VirtualKey.Down && _options.Count > 0:
                _cursor = (_cursor + (key == VirtualKey.Up ? -1 : 1) + _options.Count) % _options.Count;
                ShowOptions();
                return;
            case DialogueQuestionKind.Item when key is VirtualKey.Up or VirtualKey.Down && _items.Count > 0:
                _cursor = (_cursor + (key == VirtualKey.Up ? -1 : 1) + _items.Count) % _items.Count;
                ShowItems();
                return;
            case DialogueQuestionKind.Number when key is VirtualKey.Left or VirtualKey.Right:
                _cursor = Math.Clamp(_cursor + (key == VirtualKey.Left ? -1 : 1), 0, _digits.Length - 1);
                ShowNumber();
                return;
            case DialogueQuestionKind.Number when key is VirtualKey.Up or VirtualKey.Down:
                _digits[_cursor] = (_digits[_cursor] + (key == VirtualKey.Up ? 1 : 9)) % 10;
                ShowNumber();
                return;
            case DialogueQuestionKind.Number when key is >= VirtualKey.Number0 and <= VirtualKey.Number9:
                _digits[_cursor] = key - VirtualKey.Number0;
                _cursor = Math.Min(_cursor + 1, _digits.Length - 1);
                ShowNumber();
                return;
            case DialogueQuestionKind.Text when key == VirtualKey.Back && _entered.Length > 0:
                _entered = _entered[..^1];
                ShowText();
                return;
            case DialogueQuestionKind.Text when Letter(key, shift) is { } letter && _entered.Length < question.Letters:
                _entered += letter;
                ShowText();
                return;
        }

        if (key == VirtualKey.Enter || (key == VirtualKey.Space && question.Kind != DialogueQuestionKind.Text)) Confirm();
        else if (key == VirtualKey.Escape && question.CanCancel) Answer(question.Kind == DialogueQuestionKind.Text ? string.Empty : "0");
    }

    #endregion

    #region Boxes

    private void Use(DialogueScript script, DialoguePosition position, DialogueBackground background, DialogueFaceSide faceSide, Page? page)
    {
        // bubbles never ask: the preview leaves the question out, as the game does
        if (IsBubble && script.Question is not null)
        {
            DialogueScript lines = new();
            lines.Boxes.AddRange(script.Boxes);
            script = lines;
        }

        _script = script;
        _faceSide = faceSide;
        _page = page;
        _palette = DialoguePalette.From(gameDataService.GameSettings);
        Box.Position = position;
        Box.Background = background;
        Box.GameWidth = ViewWidth;
        Box.NameBrush = new SolidColorBrush(_palette.Highlight);
    }

    private void Draw()
    {
        var session = ++_session;
        Box.ClearAsk();

        if (_script.Boxes.Count == 0)
        {
            Bubbles.Bubbles.Clear();
            Box.IsOpen = false;
            Status = _answer ?? (_script.Question is null ? "Nothing to show yet." : string.Empty);
            return;
        }

        var box = _script.Boxes[_boxIndex];
        if (IsBubble)
        {
            DrawBubble(box, session);
            return;
        }

        Bubbles.Bubbles.Clear();
        _pages = Pages(box);
        _pageIndex = Math.Clamp(_pageIndex, 0, _pages.Count - 1);

        var last = _boxIndex == _script.Boxes.Count - 1 && _pageIndex == _pages.Count - 1;
        var stops = FaceStops();
        _step = Math.Min(_step, stops.Count);
        var whole = _step == stops.Count;
        var text = new DialogueTextModel(_pages[_pageIndex].Pieces, _palette);
        if (!whole) text.Revealed = stops[_step];
        Box.ShowArrow = whole && !(last && _script.Question is not null);
        Status = _answer ?? $"Box {_boxIndex + 1} of {_script.Boxes.Count}" + (_pages.Count > 1 ? $" · page {_pageIndex + 1} of {_pages.Count}" : string.Empty)
            + (stops.Count > 0 ? $" · face {_step + 1} of {stops.Count + 1}" : string.Empty)
            + (box.BeatBefore ? " · after a beat" : string.Empty) + (box.Auto ? " · moves on by itself" : string.Empty);
        if (_answer is not null) Box.ShowArrow = false;
        ShowBox(box, text, session).Forget();
    }

    // a Bubble block: the box's page as the game's bubble over a stand-in speaker in the middle of the view
    private void DrawBubble(DialogueBox box, int session)
    {
        Box.IsOpen = false;
        Bubbles.Bubbles.Clear();

        var (pieces, marks) = DialogueLayout.Resolve(box.Runs, values);
        _pages = DialogueLayout.Paginate(pieces, marks, DialogueBubbleLayout.TextWidth, DialogueBubbleLayout.MaxLines, DialogueBubbleLayout.FontSize);
        if (_pages.Count == 0) _pages = [new DialoguePage()];
        _pageIndex = Math.Clamp(_pageIndex, 0, _pages.Count - 1);

        var page = _pages[_pageIndex];
        var actor = box.Speaker is { } speaker ? values.Speaker(speaker) : null;
        var (textWidth, lines) = DialogueLayout.Measure(page.Pieces, DialogueBubbleLayout.TextWidth, DialogueBubbleLayout.FontSize);
        var size = DialogueBubbleLayout.SizeFor(textWidth, lines, actor is not null);
        var (x, y, tailX) = DialogueBubbleLayout.Place(new Windows.Foundation.Point(SpeakerX + (SpeakerWidth / 2), SpeakerY), size, ViewWidth, ViewHeight, []);

        var text = new DialogueTextModel(page.Pieces, _palette);
        DialogueBubbleModel bubble = new() { Name = actor?.Name, NameBrush = new SolidColorBrush(_palette.Highlight), Text = text };
        bubble.Place(x, y, size.Width, size.Height, tailX);
        Bubbles.Bubbles.Add(bubble);
        LoadIcons(text, session).Forget();

        var over = actor is not null ? $"over {actor.Name} (the player when they lead the party)" : "over the entity whose page it is";
        Status = _answer ?? $"Bubble {_boxIndex + 1} of {_script.Boxes.Count}" + (_pages.Count > 1 ? $" · part {_pageIndex + 1} of {_pages.Count}" : string.Empty)
            + $" · shown {over}";
    }

    private async Task LoadIcons(DialogueTextModel text, int session)
    {
        if (session != _session) return;
        await _pictures.LoadIcons(text);
    }

    private List<DialoguePage> Pages(DialogueBox box)
    {
        var (pieces, marks) = DialogueLayout.Resolve(box.Runs, values);
        var pages = DialogueLayout.Paginate(pieces, marks, DialogueBoxModel.TextWidthFor(Box.Background, ViewWidth));
        return pages.Count > 0 ? pages : [new DialoguePage()];
    }

    // where the page's text stops for each new face; one before the first letter is there from the start
    private List<int> FaceStops() => IsBubble || _pageIndex >= _pages.Count
        ? []
        : [.. _pages[_pageIndex].Marks.Where(x => x.Kind == DialogueRunKind.Face && x.At > 0).Select(x => x.At).Distinct()];

    // the last {face:...} the text shown so far has passed, in this page or one before it, or null for the line's own face
    private string? FaceNow()
    {
        if (_pageIndex >= _pages.Count) return null;

        var stops = FaceStops();
        var until = _step < stops.Count ? stops[_step] : int.MaxValue;
        return _pages.Take(_pageIndex).SelectMany(x => x.Marks)
            .Concat(_pages[_pageIndex].Marks.Where(x => x.At < until))
            .LastOrDefault(x => x.Kind == DialogueRunKind.Face)?.Face;
    }

    private async Task ShowBox(DialogueBox box, DialogueTextModel text, int session)
    {
        var (name, bust, onRight, _) = SpeakerOf(_boxIndex, FaceNow());
        await _pictures.LoadIcons(text);
        await _pictures.ShowSpeaker(Box, name, bust, onRight);
        if (session != _session) return;

        Box.Text = text;
        Box.IsOpen = true;
    }

    // the speaker of a box; the sides are worked out from the start of the block, since Alternate depends on who spoke before
    private (string? Name, DialogueBust? Bust, bool OnRight, Guid? Actor) SpeakerOf(int index, string? faceNow)
    {
        DialogueSides sides = new();
        (string?, DialogueBust?, bool, Guid?) result = (null, null, false, null);
        var face = _page?.Modules.OfType<FaceModule>().FirstOrDefault();
        for (var i = 0; i <= index && i < _script.Boxes.Count; i++)
        {
            if (_script.Boxes[i].Speaker is not { } speaker)
            {
                result = (null, null, false, null);
                continue;
            }

            var actor = values.Speaker(speaker);
            var database = actor is null ? null : gameDataService.Actors.FirstOrDefault(x => x.Guid == actor.Guid);
            var onRight = sides.Next(speaker, actor?.Guid.ToString() ?? speaker.Name, _faceSide);
            if (i < index) continue;

            var shown = faceNow is null ? speaker : speaker.WithFace(faceNow);
            var bust = DialogueBust.For(shown, database, locationService.GameDirectory, face?.FaceName, face?.FaceIndex);
            result = (actor is null ? speaker.Name : values.NameOf(actor), bust, onRight, actor?.Guid);
        }

        return result;
    }

    #endregion

    #region Question

    private void StartQuestion(bool keepCursor = false)
    {
        if (_script.Question is not { } question) return;

        _asking = true;
        if (!keepCursor)
        {
            _cursor = 0;
            _top = 0;
        }

        // the last box stays up under the question, as in the game
        var session = ++_session;
        Box.ClearAsk();
        if (_script.Boxes.Count > 0)
        {
            _boxIndex = _script.Boxes.Count - 1;
            _pages = Pages(_script.Boxes[_boxIndex]);
            _pageIndex = _pages.Count - 1;
            _step = WholePage;
            var text = new DialogueTextModel(_pages[_pageIndex].Pieces, _palette);
            Box.ShowArrow = false;
            ShowBox(_script.Boxes[_boxIndex], text, session).Forget();
        }
        else
        {
            Box.Text = null;
            Box.Name = null;
            Box.SetBust(null, Windows.Foundation.Rect.Empty, 0, 0);
            Box.ShowArrow = false;
            Box.IsOpen = true;
        }

        ShowChooser(question, session).Forget();

        var into = question.Variable is { Length: > 0 } variable ? $" into {variable}" : " (no variable: the answer is lost)";
        Status = question.Kind switch
        {
            DialogueQuestionKind.Choose => $"Choose{into} · arrows and Enter",
            DialogueQuestionKind.Number => $"Number{into} · arrows or digits, Enter",
            DialogueQuestionKind.Text => $"Text{into} · type, Enter",
            _ => $"Item{into} · arrows and Enter"
        } + (question.CanCancel ? ", Escape cancels" : string.Empty);

        switch (question.Kind)
        {
            case DialogueQuestionKind.Choose:
                _options = [];
                foreach (var option in question.Options)
                {
                    var passes = option.Condition is not { } condition || DialogueValues.Test(condition, values);
                    if (!passes && !option.Grey) continue;
                    var pieces = DialogueLayout.Resolve(option.Runs, values).Pieces;
                    _options.Add((option, !passes, new DialogueTextModel(pieces, passes ? _palette : _palette.Greyed())));
                }

                if (!keepCursor)
                {
                    var start = _options.FindIndex(x => x.Option.IsDefault && !x.Greyed);
                    _cursor = start >= 0 ? start : Math.Max(0, _options.FindIndex(x => !x.Greyed));
                }

                _cursor = Math.Clamp(_cursor, 0, Math.Max(0, _options.Count - 1));
                ShowOptions();
                break;
            case DialogueQuestionKind.Number:
                if (!keepCursor || _digits.Length != question.Digits) _digits = new int[question.Digits];
                _cursor = Math.Clamp(_cursor, 0, _digits.Length - 1);
                ShowNumber();
                break;
            case DialogueQuestionKind.Text:
                if (!keepCursor)
                {
                    _entered = string.Concat(DialogueLayout.Resolve(question.StartsWith, values).Pieces.Select(x => x.Text));
                    if (_entered.Length > question.Letters) _entered = _entered[..question.Letters];
                }

                ShowText();
                break;
            case DialogueQuestionKind.Item:
                _items = [.. Items(question.ItemFilter).OrderBy(x => x.Id).Select(x => (x.Id, x.Name, x.Icon))];
                _cursor = Math.Clamp(_cursor, 0, Math.Max(0, _items.Count - 1));
                ShowItems();
                break;
        }
    }

    // the one answering stands across from the last speaker; when they said the last line themselves, one bust is enough
    private async Task ShowChooser(DialogueQuestion question, int session)
    {
        var hasBox = _script.Boxes.Count > 0;
        var (_, lastBust, lastOnRight, lastActor) = hasBox ? SpeakerOf(_script.Boxes.Count - 1, FaceNow()) : (null, null, false, null);
        if (values.Chooser(question) is not { } chooser || (hasBox && chooser.Actor.Guid == lastActor)) return;
        var (_, database, speaker) = chooser;

        var bust = DialogueBust.For(speaker, database, locationService.GameDirectory, null, null);
        var onRight = hasBox && lastBust is not null ? !lastOnRight : _faceSide == DialogueFaceSide.Right;
        await _pictures.ShowChooser(Box, bust, onRight);
        if (session != _session) Box.SetChooser(null, Windows.Foundation.Rect.Empty, 0, 0);
    }

    private IEnumerable<BaseModel> Items(DialogueItemFilter filter) => filter switch
    {
        DialogueItemFilter.Consumables => gameDataService.Consumables,
        DialogueItemFilter.Ingredients => gameDataService.Ingredients,
        DialogueItemFilter.Materials => gameDataService.Materials,
        DialogueItemFilter.Equipment => gameDataService.Equipment,
        _ => values.AllItems()
    };

    private void Confirm()
    {
        if (_script.Question is not { } question) return;
        switch (question.Kind)
        {
            case DialogueQuestionKind.Choose when _options.Count == 0:
                Answer("0");
                break;
            case DialogueQuestionKind.Choose when !_options[_cursor].Greyed:
                Answer(_options[_cursor].Option.Number.ToString());
                break;
            case DialogueQuestionKind.Number:
                Answer(long.Parse(string.Concat(_digits)).ToString());
                break;
            case DialogueQuestionKind.Text:
                Answer(_entered.Trim());
                break;
            case DialogueQuestionKind.Item:
                Answer(_items.Count > 0 ? _items[_cursor].Id.ToString() : "0");
                break;
        }
    }

    // the answer goes into the test values, so the lines and Switches that read it can be checked
    private void Answer(string value)
    {
        if (_script.Question?.Variable is not { Length: > 0 } variable)
        {
            if (Plays)
            {
                _asking = false;
                Finished?.Invoke();
                return;
            }

            Status = $"Answered {(value.Length > 0 ? value : "nothing")}, but the question has no variable to keep it in.";
            return;
        }

        // a played block carries on to whatever reads the answer
        if (Plays)
        {
            _asking = false;
            test.SetVariable(variable, value);
            Finished?.Invoke();
            return;
        }

        // setting the test value draws the preview again, showing the note
        _asking = false;
        _answer = $"{variable} is now {(value.Length > 0 ? value : "empty")}. Enter starts the block again.";
        _boxIndex = Math.Max(0, _script.Boxes.Count - 1);
        test.SetVariable(variable, value);
        Draw();
    }

    private void ShowOptions()
    {
        var room = ViewHeight - DialogueBoxModel.WindowHeight - DialogueBoxModel.EdgeBottom - 60;
        var fit = Math.Max(1, (int) (room / OptionRow));
        _top = Math.Clamp(_top, Math.Max(0, _cursor - fit + 1), _cursor);
        var shown = _options.Skip(_top).Take(fit).Select((x, i) => (x.Text, x.Greyed, Selected: _top + i == _cursor)).ToArray();
        ShowOptions(shown, _top > 0, _top + fit < _options.Count, _session).Forget();
    }

    private async Task ShowOptions((DialogueTextModel Text, bool Greyed, bool Selected)[] shown, bool above, bool below, int session)
    {
        foreach (var (text, _, _) in shown) await _pictures.LoadIcons(text);
        if (session != _session) return;

        Box.Options.Clear();
        foreach (var (text, greyed, selected) in shown) Box.Options.Add(new DialogueOptionRow(text, greyed) { IsSelected = selected });
        Box.MoreAbove = above;
        Box.MoreBelow = below;
        Box.IsChoosing = true;
    }

    private void ShowNumber()
    {
        Box.Digits.Clear();
        for (var i = 0; i < _digits.Length; i++) Box.Digits.Add(new DialogueDigitRow { Value = _digits[i], IsSelected = i == _cursor });
        Box.IsNumber = true;
    }

    private void ShowText()
    {
        Box.EnteredText = _entered;
        Box.EnteredCount = $"{_entered.Length} / {_script.Question?.Letters ?? 0}";
        Box.IsTextEntry = true;
    }

    private void ShowItems()
    {
        _top = Math.Clamp(_top, Math.Max(0, _cursor - ItemRowsShown + 1), _cursor);
        var shown = _items.Skip(_top).Take(ItemRowsShown).Select((x, i) => (x.Name, x.Icon, Selected: _top + i == _cursor)).ToArray();
        ShowItems(shown, _top > 0, _top + ItemRowsShown < _items.Count, _items.Count == 0, _session).Forget();
    }

    private async Task ShowItems((string Name, GameIcon Icon, bool Selected)[] shown, bool above, bool below, bool empty, int session)
    {
        var icons = await _pictures.Icons(shown.Select(x => x.Icon).Where(x => !x.IsNone));
        if (session != _session) return;

        Box.Items.Clear();
        foreach (var (name, icon, selected) in shown)
        {
            DialogueItemRow row = new(name, 1) { IsSelected = selected };
            row.SetIcon(icons.GetValueOrDefault(icon));
            Box.Items.Add(row);
        }

        Box.MoreAbove = above;
        Box.MoreBelow = below;
        Box.HasNoItems = empty;
        Box.IsItem = true;
    }

    private static char? Letter(VirtualKey key, bool shift) => key switch
    {
        >= VirtualKey.A and <= VirtualKey.Z => (char) (shift ? 'A' + (key - VirtualKey.A) : 'a' + (key - VirtualKey.A)),
        >= VirtualKey.Number0 and <= VirtualKey.Number9 => (char) ('0' + (key - VirtualKey.Number0)),
        VirtualKey.Space => ' ',
        _ => null
    };

    #endregion
}
