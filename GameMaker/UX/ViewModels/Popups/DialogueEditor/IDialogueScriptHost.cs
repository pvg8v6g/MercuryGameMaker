namespace GameMaker.UX.ViewModels.Popups.DialogueEditor;

/// <summary>A change to make in the script: replace Length letters at Start with Insert, leaving the caret after it.</summary>
public sealed record DialogueScriptEdit(int Start, int Length, string Insert);

/// <summary>
/// What the Dialogue editor's markdown box (DialogueScriptBehavior) talks to: it reports edits and the caret, and
/// asks for the autocomplete. Line breaks are always "\n" here.
/// </summary>
public interface IDialogueScriptHost
{
    /// <summary>The script the box starts with.</summary>
    string Script { get; }

    /// <summary>The text changed. Typed is false for an undo or redo, which offers no suggestions.</summary>
    void Edited(string text, int caret, bool typed);

    void CaretMoved(int caret);

    bool IsSuggesting { get; }

    void MoveSuggestion(int delta);

    /// <summary>The edit the selected suggestion makes, closing the list. Null when there's nothing to accept.</summary>
    DialogueScriptEdit? AcceptSuggestion();

    void CloseSuggestions();

    /// <summary>Asks the box to select a line (counting from 1), such as a warning's.</summary>
    event EventHandler<int>? LineRequested;

    /// <summary>A suggestion was clicked: the box accepts it.</summary>
    event EventHandler? SuggestionPicked;

    /// <summary>Asks the box to make an edit, such as an example put in from the writing guide.</summary>
    event EventHandler<DialogueScriptEdit>? EditRequested;
}
