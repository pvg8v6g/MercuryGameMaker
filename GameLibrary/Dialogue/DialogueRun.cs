namespace GameLibrary.Dialogue;

public enum DialogueRunKind
{
    // plain text in the run's style
    Text,

    // a value tag ({var:chapter}, {item:Potion}), printed when the box is shown
    Value,

    // a line break inside the box
    LineBreak,

    // {pause} or {pause:1.5}: typing stops for Seconds
    Pause,

    // {wait}: typing stops until the player presses the key
    Wait,

    // {face:happy}: the speaker's face changes here, Text is the face as written (a name, a number or none)
    Face
}

public enum DialogueTextSize
{
    Normal,
    Big,
    Small
}

public enum DialogueTextSpeed
{
    Normal,
    Slow,
    Fast
}

/// <summary>How a run looks and types. Color is a name from the game's palette (Dialogue page), null for the text colour.</summary>
public readonly record struct DialogueTextStyle(
    bool Bold,
    bool Italic,
    bool Highlight,
    string? Color,
    DialogueTextSize Size,
    DialogueTextSpeed Speed);

/// <summary>A piece of a box: styled text, a value tag, a line break, a pause or a change of face (Line is where it's written).</summary>
public sealed record DialogueRun(DialogueRunKind Kind, DialogueTextStyle Style, string Text = "", DialogueTag? Tag = null, double Seconds = 0, int Line = 0);
