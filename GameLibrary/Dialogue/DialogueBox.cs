using GameLibrary.Enumerations;

namespace GameLibrary.Dialogue;

/// <summary>One paragraph of the markdown: one box in the window (a long one carries on in the next box by itself).</summary>
public sealed class DialogueBox(int line)
{
    // the paragraph's first and last line in the markdown, so the editor's preview can follow the cursor
    public int Line { get; } = line;

    public int EndLine { get; set; } = line;

    // who says it, null for narration (no name, no face)
    public DialogueSpeaker? Speaker { get; set; }

    // a --- came before this box: the window closes for a moment and opens again
    public bool BeatBefore { get; set; }

    // {auto}: moves on by itself once the player has had time to read it
    public bool Auto { get; set; }

    public List<DialogueRun> Runs { get; } = [];
}

/// <summary>
/// The speaker of a line as written: an actor's name (**Rusk**), an actor by tag (**{actor:3}**) or anyone else
/// (**Harbour Guard**), with the face and side from *(eyeroll, right)*. Whether a name is an actor is decided when
/// the line is shown, so a free speaker needs no setup.
/// </summary>
public sealed class DialogueSpeaker(string name)
{
    // the name as written, without the asterisks
    public string Name => name;

    // set when the speaker was written as a tag ({actor:3}, {party:1}, {leader})
    public DialogueTag? Tag { get; init; }

    // the expression by name (*(eyeroll)*), null for the default face
    public string? Expression { get; set; }

    // the expression by cell number (*(4)*), counting from 1 like the face files
    public int? ExpressionNumber { get; set; }

    // *(no face)*: no bust even when the speaker has one
    public bool NoFace { get; set; }

    // *(left)* or *(right)* for this line only, null to follow the block's Face Side
    public DialogueFaceSide? Side { get; set; }

    /// <summary>The same speaker with another face, as written in {face:...}: a name, a number counting from 1, or none.</summary>
    public DialogueSpeaker WithFace(string face)
    {
        var speaker = new DialogueSpeaker(name) { Tag = Tag, Side = Side };
        if (face.ToLowerInvariant() is "no face" or "noface" or "none") speaker.NoFace = true;
        else if (int.TryParse(face, out var number)) speaker.ExpressionNumber = number;
        else speaker.Expression = face;
        return speaker;
    }
}
