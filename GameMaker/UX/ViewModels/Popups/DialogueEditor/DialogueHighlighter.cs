using System.Text.RegularExpressions;

namespace GameMaker.UX.ViewModels.Popups.DialogueEditor;

public enum DialogueSpanKind
{
    Speaker,
    Expression,
    Tag,
    Question,
    Variable,
    Option,
    Note,
    Beat,
    Stage,
    Markup
}

public readonly record struct DialogueSpan(int Start, int Length, DialogueSpanKind Kind);

/// <summary>
/// Colours for the Dialogue editor's markdown (DialogueSystem.md 8.12): speakers, expressions, tags, the question and
/// the writer's notes. Reads the text line by line the way the parser does; later spans win over earlier ones.
/// </summary>
public static partial class DialogueHighlighter
{
    #region Patterns

    [GeneratedRegex(@"^\s*>")]
    private static partial Regex NotePattern();

    [GeneratedRegex(@"^\s*#")]
    private static partial Regex HeadingPattern();

    [GeneratedRegex(@"^\s*-{3,}\s*$")]
    private static partial Regex BeatPattern();

    [GeneratedRegex(@"^\s*\*\*(?:Choose|Number|Text|Item):\*\*.*$")]
    private static partial Regex QuestionPattern();

    [GeneratedRegex(@"`[^`]*`?")]
    private static partial Regex VariablePattern();

    [GeneratedRegex(@"^\s*-\s*(?:▸\s*)?")]
    private static partial Regex OptionPattern();

    // **Rusk** *(eyeroll)*: and **Rusk:**
    [GeneratedRegex(@"^(?<speaker>\s*\*\*[^*]+?\*\*)(?<face>\s*\*?\([^)]*\)\*?)?\s*:")]
    private static partial Regex SpeakerPattern();

    [GeneratedRegex(@"^(?<speaker>\s*\*\*[^*]+?:\*\*)")]
    private static partial Regex SpeakerColonPattern();

    // Rusk (eyeroll):
    [GeneratedRegex(@"^(?<speaker>\s*(?:\{[^}]+\}|\p{Lu}[^:*(){}]{0,40}?))(?<face>\s*\([^)]*\))\s*:")]
    private static partial Regex ShorthandPattern();

    [GeneratedRegex(@"^\s*\*(?!\*)[^*]+\*\s*$")]
    private static partial Regex StagePattern();

    // a tag, with one tag nested inside it ({item:{var:pick}})
    [GeneratedRegex(@"\{(?:[^{}]|\{[^{}]*\})*\}?")]
    private static partial Regex TagPattern();

    [GeneratedRegex(@"\*\*|==")]
    private static partial Regex MarkupPattern();

    #endregion

    public static List<DialogueSpan> Spans(string text)
    {
        List<DialogueSpan> spans = [];
        var start = 0;
        var inQuestion = false;
        foreach (var line in text.Split('\n'))
        {
            Line(line, start, ref inQuestion, spans);
            start += line.Length + 1;
        }

        return spans;
    }

    private static void Line(string line, int start, ref bool inQuestion, List<DialogueSpan> spans)
    {
        if (NotePattern().IsMatch(line) || HeadingPattern().IsMatch(line))
        {
            spans.Add(new DialogueSpan(start, line.Length, DialogueSpanKind.Note));
            return;
        }

        if (BeatPattern().IsMatch(line))
        {
            spans.Add(new DialogueSpan(start, line.Length, DialogueSpanKind.Beat));
            return;
        }

        if (QuestionPattern().IsMatch(line))
        {
            inQuestion = true;
            spans.Add(new DialogueSpan(start, line.Length, DialogueSpanKind.Question));
            foreach (Match match in VariablePattern().Matches(line)) spans.Add(new DialogueSpan(start + match.Index, match.Length, DialogueSpanKind.Variable));
            return;
        }

        if (StagePattern().IsMatch(line))
        {
            spans.Add(new DialogueSpan(start, line.Length, DialogueSpanKind.Stage));
            return;
        }

        if (inQuestion && OptionPattern().Match(line) is { Success: true } option)
        {
            spans.Add(new DialogueSpan(start + option.Index, option.Length, DialogueSpanKind.Option));
        }
        else if (SpeakerPattern().Match(line) is { Success: true } speaker)
        {
            Group(speaker, "speaker", start, DialogueSpanKind.Speaker, spans);
            Group(speaker, "face", start, DialogueSpanKind.Expression, spans);
        }
        else if (SpeakerColonPattern().Match(line) is { Success: true } colon)
        {
            Group(colon, "speaker", start, DialogueSpanKind.Speaker, spans);
        }
        else if (ShorthandPattern().Match(line) is { Success: true } shorthand)
        {
            Group(shorthand, "speaker", start, DialogueSpanKind.Speaker, spans);
            Group(shorthand, "face", start, DialogueSpanKind.Expression, spans);
        }

        var speakerEnd = spans.Count > 0 && spans[^1].Start >= start ? spans.Where(x => x.Start >= start).Max(x => x.Start + x.Length) : start;
        foreach (Match markup in MarkupPattern().Matches(line))
        {
            if (start + markup.Index >= speakerEnd) spans.Add(new DialogueSpan(start + markup.Index, markup.Length, DialogueSpanKind.Markup));
        }

        foreach (Match tag in TagPattern().Matches(line)) spans.Add(new DialogueSpan(start + tag.Index, tag.Length, DialogueSpanKind.Tag));
    }

    private static void Group(Match match, string name, int start, DialogueSpanKind kind, List<DialogueSpan> spans)
    {
        var group = match.Groups[name];
        if (!group.Success || group.Length == 0) return;

        // leading spaces stay plain
        var value = group.Value;
        var trimmed = value.TrimStart();
        spans.Add(new DialogueSpan(start + group.Index + (value.Length - trimmed.Length), trimmed.Length, kind));
    }
}
