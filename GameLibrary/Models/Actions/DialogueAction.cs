using GameLibrary.Dialogue;
using GameLibrary.Enumerations;

namespace GameLibrary.Models.Actions;

/// <summary>
/// A whole exchange written in the dialogue markdown (DialogueSystem.md section 8.2), with the look settings from 8.8.
/// </summary>
public partial class DialogueAction : PageAction
{
    // the markdown: speakers, lines, value tags and the question at the end
    public string Script
    {
        get;
        set => SetField(ref field, value);
    } = string.Empty;

    public DialoguePosition Position
    {
        get;
        set => SetField(ref field, value);
    }

    public DialogueBackground Background
    {
        get;
        set => SetField(ref field, value);
    }

    public DialogueFaceSide FaceSide
    {
        get;
        set => SetField(ref field, value);
    }

    public DialogueStyle Style
    {
        get;
        set => SetField(ref field, value);
    }

    // a Bubble block (8.10): whether the page waits until its last bubble has faded, or carries on at once so the
    // player keeps walking while people talk
    public bool BubbleWaits
    {
        get;
        set => SetField(ref field, value);
    } = true;

    // the page list shows the block's lines the way the script reads (Rusk (eyeroll): You said...), and its question
    public override string ToString()
    {
        var script = DialogueParser.Parse(Script);
        List<string> lines = [];
        foreach (var box in script.Boxes.Take(ShownLines))
        {
            var text = DialogueParser.PlainText(box.Runs).Trim();
            var speaker = box.Speaker is { } who ? who.Expression is { } face ? $"{who.Name} ({face}): " : $"{who.Name}: " : string.Empty;
            lines.Add(speaker + text);
        }

        if (script.Boxes.Count > ShownLines) lines.Add($"… {script.Boxes.Count - ShownLines} more");
        if (script.Question is { } question)
        {
            var options = question.Options.Select(x => DialogueParser.PlainText(x.Runs).Trim().Trim('"', '“', '”'));
            var asks = question.Kind == DialogueQuestionKind.Choose ? $" ({string.Join(" / ", options)})" : string.Empty;
            lines.Add($"{question.Kind}: {question.Variable}{asks}");
        }

        var result = Style switch
        {
            DialogueStyle.Bubble => BubbleWaits ? "Dialogue (bubbles)" : "Dialogue (bubbles, doesn't wait)",
            DialogueStyle.Skit => "Dialogue (skit)",
            _ => "Dialogue"
        };
        foreach (var line in lines) result += $"\n    {Cut(line)}";
        return result;
    }

    // a long line is cut so the row stays readable
    private static string Cut(string line) => line.Length > 90 ? line[..90] + "…" : line;

    private const int ShownLines = 6;
}
