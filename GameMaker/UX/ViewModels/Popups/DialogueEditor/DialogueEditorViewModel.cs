using System.Collections.ObjectModel;
using GameLibrary.Commands;
using GameLibrary.Dialogue;
using GameLibrary.Enumerations;
using GameLibrary.Models;
using GameLibrary.Models.Actions;
using GameLibrary.Models.Fighter;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Graphics;
using GameLibrary.Services.Location;
using MercuryLibrary.WinUI3Components;
using Microsoft.UI.Input;
using Windows.System;
using Windows.UI.Core;

namespace GameMaker.UX.ViewModels.Popups.DialogueEditor;

/// <summary>
/// The Dialogue editor (DialogueSystem.md 8.12): the block's markdown with colours and autocomplete, the game's own
/// dialogue box as a live preview following the cursor, the look settings, test values and the parser's warnings.
/// Works on a copy; Apply puts it on the action.
/// </summary>
public class DialogueEditorViewModel : PropertyChangedUpdater, IDialogueScriptHost
{
    #region Fields

    private readonly DialogueAction _action;
    private readonly Page? _page;
    private readonly EditorDialogueValues _values;
    private readonly DialogueCompletions _completions;
    private DialogueScript _script = new();
    private DialogueCompletion? _completion;
    private int _caret;
    private int _line = 1;
    private readonly IReadOnlyList<DialogueHelpSection> _help;

    #endregion

    #region Construction

    public DialogueEditorViewModel(
        DialogueAction action,
        Page? page,
        IGameDataService gameDataService,
        IGraphicsService graphicsService,
        ILocationService locationService)
    {
        _action = action;
        _page = page;
        Script = action.Script;
        Position = action.Position;
        Background = action.Background;
        FaceSide = action.FaceSide;
        Style = action.Style;
        BubbleWaits = action.BubbleWaits;
        Actors = gameDataService.Actors;

        _values = new EditorDialogueValues(gameDataService, Test);
        _completions = new DialogueCompletions(gameDataService, locationService, _values, Test);
        Preview = new DialoguePreview(gameDataService, graphicsService, locationService, _values, Test) { IsBubble = IsBubble };

        _help = DialogueHelp.Build(InsertExample);
        FilterHelp();

        // someone opening an empty block for the first time sees the guide first
        IsHelpOpen = string.IsNullOrWhiteSpace(Script);

        Parse();
        Preview.ShowLine(_script, Position, Background, FaceSide, _page, 1);
        Test.Changed += OnTestChanged;
    }

    #endregion

    #region Events

    public event EventHandler<int>? LineRequested;

    public event EventHandler? SuggestionPicked;

    public event EventHandler<DialogueScriptEdit>? EditRequested;

    #endregion

    #region Properties

    public string Script { get; private set; }

    public DialoguePosition Position
    {
        get;
        set
        {
            if (SetField(ref field, value)) Refresh();
        }
    }

    public DialogueBackground Background
    {
        get;
        set
        {
            if (SetField(ref field, value)) Refresh();
        }
    }

    public DialogueFaceSide FaceSide
    {
        get;
        set
        {
            if (SetField(ref field, value)) Refresh();
        }
    }

    public DialogueStyle Style
    {
        get;
        set
        {
            if (!SetField(ref field, value)) return;
            OnPropertyChanged(nameof(IsBubble));
            OnPropertyChanged(nameof(IsWindow));
            if (Preview is null) return;
            Preview.IsBubble = IsBubble;
            Parse();
            Refresh();
        }
    }

    // a Bubble block (8.10) shows its lines over the speakers' heads, and a Skit block (11.5) always shows at the bottom
    // with the skit's busts; Position, Background and Face Side only apply to a Window block
    public bool IsBubble => Style == DialogueStyle.Bubble;

    public bool IsWindow => Style == DialogueStyle.Window;

    // a Bubble block: whether the page waits for its last bubble to fade
    public bool BubbleWaits
    {
        get;
        set => SetField(ref field, value);
    }

    public DialoguePreview Preview { get; }

    public DialogueTestValues Test => DialogueTestValues.Session;

    public ObservableCollection<Fighter> Actors { get; }

    public ObservableCollection<DialogueWarning> Warnings { get; } = [];

    public bool HasWarnings => Warnings.Count > 0;

    public string WarningsHeader => Warnings.Count switch
    {
        0 => "No warnings",
        1 => "1 warning",
        var count => $"{count} warnings"
    };

    public ObservableCollection<DialogueSuggestion> Suggestions { get; } = [];

    public int SelectedSuggestionIndex
    {
        get;
        set => SetField(ref field, value);
    }

    public bool IsSuggesting
    {
        get;
        private set => SetField(ref field, value);
    }

    /// <summary>The writing guide shows in place of the preview.</summary>
    public bool IsHelpOpen
    {
        get;
        set
        {
            if (SetField(ref field, value)) OnPropertyChanged(nameof(IsPreviewShown));
        }
    }

    public bool IsPreviewShown => !IsHelpOpen;

    public string HelpFilter
    {
        get;
        set
        {
            if (SetField(ref field, value)) FilterHelp();
        }
    } = string.Empty;

    public ObservableCollection<DialogueHelpSection> HelpSections { get; } = [];

    public bool HasNoHelpMatches => HelpSections.Count == 0;

    #endregion

    #region Commands

    public RelayCommand PreviewClickCommand => field ??= new RelayCommand(Preview.Advance);

    // only the keys the game's box takes, so Tab still moves on
    public RelayCommand<VirtualKey> PreviewKeyCommand => field ??= new RelayCommand<VirtualKey>(PreviewKey, IsPreviewKey);

    public RelayCommand<DialogueWarning> JumpToWarningCommand => field ??= new RelayCommand<DialogueWarning>(x => LineRequested?.Invoke(this, x.Line));

    public RelayCommand<DialogueSuggestion> PickSuggestionCommand => field ??= new RelayCommand<DialogueSuggestion>(PickSuggestion);

    public RelayCommand AddVariableCommand => field ??= new RelayCommand(() => Test.Variables.Add(new TestVariable()));


    public RelayCommand AddSwitchCommand => field ??= new RelayCommand(() => Test.Switches.Add(new TestSwitch()));


    public RelayCommand AddRenameCommand => field ??= new RelayCommand(() => Test.Renames.Add(new TestRename { Actors = Actors, Actor = Actors.FirstOrDefault() }));


    public RelayCommand AddInfluenceCommand => field ??= new RelayCommand(() => Test.Influence.Add(new TestInfluence { Actors = Actors, Actor = Actors.FirstOrDefault() }));


    #endregion

    #region Methods

    /// <summary>Puts the edits on the action (Done).</summary>
    public void Apply()
    {
        Test.Changed -= OnTestChanged;
        _action.Script = Script;
        _action.Position = Position;
        _action.Background = Background;
        _action.FaceSide = FaceSide;
        _action.Style = Style;
        _action.BubbleWaits = BubbleWaits;
    }

    /// <summary>Stops listening to the shared test values (Cancel).</summary>
    public void Close() => Test.Changed -= OnTestChanged;

    #endregion

    #region Script Box

    public void Edited(string text, int caret, bool typed)
    {
        Script = text;
        _caret = caret;
        _line = LineAt(text, caret);
        Parse();
        Test.AddUsed(_script);
        Preview.ShowLine(_script, Position, Background, FaceSide, _page, _line);

        if (typed) Suggest(text, caret);
        else CloseSuggestions();
    }

    public void CaretMoved(int caret)
    {
        if (caret == _caret) return;
        _caret = caret;

        // moving the caret away from the word being completed closes the list
        if (_completion is { } completion && (caret < completion.Start || caret > completion.Start + completion.Length + 1)) CloseSuggestions();

        var line = LineAt(Script, caret);
        if (line == _line) return;
        _line = line;
        Preview.ShowLine(_script, Position, Background, FaceSide, _page, line);
    }

    public void MoveSuggestion(int delta)
    {
        if (Suggestions.Count == 0) return;
        SelectedSuggestionIndex = Math.Clamp(SelectedSuggestionIndex + delta, 0, Suggestions.Count - 1);
    }

    public DialogueScriptEdit? AcceptSuggestion()
    {
        if (_completion is not { } completion || SelectedSuggestionIndex < 0 || SelectedSuggestionIndex >= Suggestions.Count)
        {
            CloseSuggestions();
            return null;
        }

        var suggestion = Suggestions[SelectedSuggestionIndex];
        CloseSuggestions();
        return new DialogueScriptEdit(completion.Start, completion.Length, suggestion.Insert);
    }

    public void CloseSuggestions()
    {
        _completion = null;
        IsSuggesting = false;
        Suggestions.Clear();
    }

    #endregion

    #region Private Methods

    private void Parse()
    {
        _script = DialogueParser.Parse(Script, _values);
        if (IsBubble && _script.Question is { } question)
        {
            _script.Warnings.Add(new DialogueWarning(question.Line, "Bubbles can't ask questions, so this one is left out. Use the Window style to ask it."));
            _script.Warnings.Sort((a, b) => a.Line.CompareTo(b.Line));
        }

        Warnings.Clear();
        foreach (var warning in _script.Warnings) Warnings.Add(warning);
        OnPropertyChanged(nameof(HasWarnings));
        OnPropertyChanged(nameof(WarningsHeader));
    }

    private void FilterHelp()
    {
        HelpSections.Clear();
        foreach (var section in _help)
        {
            if (section.Filter(HelpFilter.Trim()) is { } shown) HelpSections.Add(shown);
        }

        OnPropertyChanged(nameof(HasNoHelpMatches));
    }

    // a line or a question goes in as its own paragraph after the caret's line; a tag goes in at the caret
    private void InsertExample(DialogueHelpEntry entry)
    {
        var start = Math.Clamp(_caret, 0, Script.Length);
        var text = entry.Example;

        if (entry.Block)
        {
            var lineEnd = Script.IndexOf('\n', start);
            start = lineEnd < 0 ? Script.Length : lineEnd;
            var before = Script[..start];
            if (before.Trim().Length > 0 && !before.EndsWith("\n\n")) text = (before.EndsWith('\n') ? "\n" : "\n\n") + text;

            // keep it apart from a paragraph that follows straight after
            var after = Script[start..];
            if (after.StartsWith('\n') && !after.StartsWith("\n\n")) text += "\n";
        }

        EditRequested?.Invoke(this, new DialogueScriptEdit(start, 0, text));
    }

    private void Refresh() => Preview?.Refresh(_script, Position, Background, FaceSide, _page);

    private void OnTestChanged(object? sender, EventArgs e)
    {
        // the warnings can change too: a variable set to an item's name, a renamed speaker
        Parse();
        Refresh();
    }

    private void Suggest(string text, int caret)
    {
        _completion = _completions.Find(text, caret);
        Suggestions.Clear();
        if (_completion is null)
        {
            IsSuggesting = false;
            return;
        }

        foreach (var suggestion in _completion.Suggestions) Suggestions.Add(suggestion);
        SelectedSuggestionIndex = 0;
        IsSuggesting = true;
    }

    private void PickSuggestion(DialogueSuggestion suggestion)
    {
        var index = Suggestions.IndexOf(suggestion);
        if (index < 0) return;
        SelectedSuggestionIndex = index;
        SuggestionPicked?.Invoke(this, EventArgs.Empty);
    }

    private void PreviewKey(VirtualKey key)
    {
        var shift = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift).HasFlag(CoreVirtualKeyStates.Down);
        Preview.Key(key, shift);
    }

    private static bool IsPreviewKey(VirtualKey key) => key is VirtualKey.Enter or VirtualKey.Space or VirtualKey.Escape or VirtualKey.Back
        or VirtualKey.Up or VirtualKey.Down or VirtualKey.Left or VirtualKey.Right
        or >= VirtualKey.A and <= VirtualKey.Z or >= VirtualKey.Number0 and <= VirtualKey.Number9;

    private static int LineAt(string text, int caret)
    {
        var line = 1;
        var end = Math.Min(caret, text.Length);
        for (var i = 0; i < end; i++)
        {
            if (text[i] == '\n') line++;
        }

        return line;
    }

    #endregion
}
