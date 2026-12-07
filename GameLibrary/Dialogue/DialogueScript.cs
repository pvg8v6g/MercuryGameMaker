namespace GameLibrary.Dialogue;

/// <summary>
/// A Dialogue block's markdown after parsing (DialogueSystem.md 8.2 - 8.6): the boxes in order, the question at the
/// end and everything the parser flagged. The engine plays it, the editor previews it and script import checks it.
/// </summary>
public sealed class DialogueScript
{
    public List<DialogueBox> Boxes { get; } = [];

    // the question the last box asks, null when the block asks nothing
    public DialogueQuestion? Question { get; set; }

    public List<DialogueWarning> Warnings { get; } = [];
}

/// <summary>Something the writer should look at. Line counts from 1, like the editor's line numbers.</summary>
public sealed record DialogueWarning(int Line, string Message)
{
    public override string ToString() => $"Line {Line}: {Message}";
}
