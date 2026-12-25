using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using GameLibrary.Enumerations;

namespace GameLibrary.Dialogue;

/// <summary>
/// Reads a Dialogue block's markdown (DialogueSystem.md 8.2 - 8.6) into boxes, value tags and the question, with a
/// warning and its line for everything it can't use. It never fails: a half-written block still parses, so the
/// editor's preview keeps drawing while the writer types. The script format (PartyTalk.md section 5) reads too, and
/// what belongs in actions instead (influence, nested option lines, **If**, **Sets:**) is warned about and left out.
/// </summary>
public static partial class DialogueParser
{
    // {pause} on its own, in seconds
    public const double DefaultPause = 0.25;

    // options longer than this are usually a line of dialogue that belongs before the question
    public const int LongOption = 120;

    #region Patterns

    // **Rusk** *(eyeroll)*: text, also with plain brackets: **Rusk** (eyeroll): text
    [GeneratedRegex(@"^\*\*(?<name>[^*]+?)\*\*(?:\s*\*?\((?<face>[^)]*)\)\*?)?\s*:\s*(?<text>.*)$")]
    private static partial Regex SpeakerPattern();

    // **Rusk:** text
    [GeneratedRegex(@"^\*\*(?<name>[^*:]+):\*\*\s*(?<text>.*)$")]
    private static partial Regex SpeakerColonInsidePattern();

    // the shorthand Rusk (eyeroll): text, the name starts with a capital (or is a tag) so narration isn't mistaken for it
    [GeneratedRegex(@"^(?<name>\{[^}]+\}|\p{Lu}[^:*(){}]{0,40}?)\s*\((?<face>[^)]*)\)\s*:\s*(?<text>.*)$")]
    private static partial Regex ShorthandPattern();

    // **Choose:** `var` | cancel (the older · works too)
    [GeneratedRegex(@"^\*\*(?<kind>Choose|Number|Text|Item):\*\*\s*(?<rest>.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex QuestionPattern();

    // *A stage direction.* on its own
    [GeneratedRegex(@"^\*(?!\*)[^*]+\*$")]
    private static partial Regex StageDirectionPattern();

    // the script's influence change at the end of a line or option:  | `Rusk +3`  or  | `Rusk -1, Odette +1`
    [GeneratedRegex(@"\s*[|·]\s*`[^`]*[+-]\s*\d+[^`]*`\s*$")]
    private static partial Regex InfluencePattern();

    [GeneratedRegex(@"^-{3,}$")]
    private static partial Regex BeatPattern();

    [GeneratedRegex(@"^(?<left>.+?)\s*(?<op>>=|<=|!=|==|=|>|<)\s*(?<right>.+)$")]
    private static partial Regex ComparisonPattern();

    [GeneratedRegex(@"^(?<count>\d+)\s*(?<unit>digits?|letters?)$", RegexOptions.IgnoreCase)]
    private static partial Regex LengthPattern();

    [GeneratedRegex(@"^starts\s+(?<text>.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex StartsPattern();

    #endregion

    /// <summary>
    /// Parses a block's markdown. With values, broken references (unknown actors, faces, items and so on) are warned
    /// about too.
    /// </summary>
    public static DialogueScript Parse(string? markdown, IDialogueValues? values = null)
    {
        DialogueScript script = new();
        var lines = (markdown ?? string.Empty).ReplaceLineEndings("\n").Split('\n');
        List<(int Line, string Text)> paragraph = [];
        var beat = false;

        // the list under an **If** or **Sets:** is skipped with it
        var skipList = false;

        for (var i = 0; i < lines.Length; i++)
        {
            var number = i + 1;
            var text = lines[i].Trim();

            if (text.Length == 0)
            {
                Flush();
                continue;
            }

            // a note for the writer
            if (text.StartsWith('>')) continue;

            if (text.StartsWith('#'))
            {
                script.Warnings.Add(new DialogueWarning(number, "Headings aren't shown in game."));
                continue;
            }

            if (BeatPattern().IsMatch(text))
            {
                Flush();
                beat = true;
                continue;
            }

            if (QuestionPattern().Match(text) is { Success: true } question)
            {
                Flush();
                script.Question = ParseQuestion(script, question, number, lines, i + 1);
                break;
            }

            paragraph.Add((number, lines[i]));
        }

        Flush();
        if (values is not null) DialogueValues.Check(script, values);
        script.Warnings.Sort((a, b) => a.Line.CompareTo(b.Line));
        return script;

        void Flush()
        {
            if (paragraph.Count == 0) return;
            if (ParseParagraph(script, paragraph, ref skipList) is { } box)
            {
                box.BeatBefore = beat && script.Boxes.Count > 0;
                beat = false;
                script.Boxes.Add(box);
            }

            paragraph.Clear();
        }
    }

    /// <summary>A text's words without styling or tags (tags show as written), for labels such as a Switch case's.</summary>
    public static string PlainText(IEnumerable<DialogueRun> runs)
    {
        StringBuilder text = new();
        foreach (var run in runs)
        {
            switch (run.Kind)
            {
                case DialogueRunKind.Text:
                    text.Append(run.Text);
                    break;
                case DialogueRunKind.Value:
                    text.Append(run.Tag?.Raw);
                    break;
                case DialogueRunKind.LineBreak:
                    text.Append(' ');
                    break;
            }
        }

        return text.ToString().Trim();
    }

    #region Paragraphs

    private static DialogueBox? ParseParagraph(DialogueScript script, List<(int Line, string Text)> paragraph, ref bool skipList)
    {
        var (firstLine, firstRaw) = paragraph[0];
        var first = firstRaw.Trim();

        // logic belongs in actions around the block
        if (first.StartsWith("**If**", StringComparison.OrdinalIgnoreCase))
        {
            script.Warnings.Add(new DialogueWarning(firstLine, "**If** isn't part of a Dialogue block: use an If (Branch) action around the lines it guards."));
            skipList = true;
            return null;
        }

        if (first.StartsWith("**Sets:**", StringComparison.OrdinalIgnoreCase))
        {
            script.Warnings.Add(new DialogueWarning(firstLine, "**Sets:** isn't part of a Dialogue block: use a Set Switch action after it."));
            skipList = true;
            return null;
        }

        if (first.StartsWith('-'))
        {
            if (!skipList) script.Warnings.Add(new DialogueWarning(firstLine, "A list isn't shown in game. Lists only go under a **Choose:** at the end of the block."));
            return null;
        }

        skipList = false;

        // a stage direction is for the writer, the actions around the block do what it says
        var joined = string.Join(' ', paragraph.Select(x => x.Text.Trim()));
        if (StageDirectionPattern().IsMatch(joined)) return null;

        DialogueBox box = new(firstLine) { EndLine = paragraph[^1].Line };
        var text = first;
        if (SpeakerPattern().Match(first) is { Success: true } spoken)
        {
            box.Speaker = ParseSpeaker(script, spoken.Groups["name"].Value, spoken.Groups["face"].Value, firstLine);
            text = spoken.Groups["text"].Value;
        }
        else if (SpeakerColonInsidePattern().Match(first) is { Success: true } colonInside)
        {
            box.Speaker = ParseSpeaker(script, colonInside.Groups["name"].Value, string.Empty, firstLine);
            text = colonInside.Groups["text"].Value;
        }
        else if (ShorthandPattern().Match(first) is { Success: true } shorthand)
        {
            box.Speaker = ParseSpeaker(script, shorthand.Groups["name"].Value, shorthand.Groups["face"].Value, firstLine);
            text = shorthand.Groups["text"].Value;
        }

        // the paragraph's lines become one text with line breaks, each piece remembering the line it came from
        StringBuilder body = new();
        List<(int Start, int Line)> starts = [];
        for (var i = 0; i < paragraph.Count; i++)
        {
            var (line, raw) = paragraph[i];
            var piece = i == 0 ? text : raw.Trim();
            if (InfluencePattern().Match(piece) is { Success: true } influence)
            {
                script.Warnings.Add(new DialogueWarning(line, "Influence changes aren't part of the text: use a Change Influence action next to the block."));
                piece = piece[..influence.Index];
            }

            if (i > 0) body.Append('\n');
            starts.Add((body.Length, line));
            body.Append(piece.Trim());
        }

        ParseInline(script, body.ToString(), LineAt(starts), box.Runs, box);
        if (box.Runs.Count == 0 || box.Runs.All(x => x.Kind == DialogueRunKind.LineBreak))
        {
            var who = box.Speaker is null ? "This line" : $"**{box.Speaker.Name}**";
            script.Warnings.Add(new DialogueWarning(firstLine, $"{who} has nothing to say, so the box is left out."));
            return null;
        }

        return box;
    }

    private static DialogueSpeaker ParseSpeaker(DialogueScript script, string name, string face, int line)
    {
        name = name.Trim();
        DialogueTag? tag = null;
        if (name.Length > 2 && name[0] == '{' && name[^1] == '}')
        {
            tag = ParseTag(script, name[1..^1], line);
            if (tag is not null && tag.Kind is not (DialogueTag.Actor or DialogueTag.Party or DialogueTag.Leader))
            {
                script.Warnings.Add(new DialogueWarning(line, $"A speaker tag has to be an actor ({{actor:3}}, {{party:1}} or {{leader}}), not {tag.Raw}."));
                tag = null;
            }
        }

        DialogueSpeaker speaker = new(name) { Tag = tag };
        foreach (var part in face.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            switch (part.ToLowerInvariant())
            {
                case "left":
                    speaker.Side = DialogueFaceSide.Left;
                    break;
                case "right":
                    speaker.Side = DialogueFaceSide.Right;
                    break;
                case "no face" or "noface" or "none":
                    speaker.NoFace = true;
                    break;
                default:
                    if (speaker.Expression is not null || speaker.ExpressionNumber is not null)
                    {
                        script.Warnings.Add(new DialogueWarning(line, $"A line has one face: \"{part}\" is ignored."));
                    }
                    else if (int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
                    {
                        if (number < 1) script.Warnings.Add(new DialogueWarning(line, "Face numbers start at 1."));
                        else speaker.ExpressionNumber = number;
                    }
                    else
                    {
                        speaker.Expression = part;
                    }

                    break;
            }
        }

        return speaker;
    }

    #endregion

    #region Question

    [GeneratedRegex(@"^(?:\*\*)?(?<name>\{[^}]+\}|\p{Lu}[^*(){}]*?)(?:\*\*)?\s*(?:\*?\((?<face>[^)]*)\)\*?)?$")]
    private static partial Regex ChooserPattern();

    private static DialogueQuestion ParseQuestion(DialogueScript script, Match match, int line, string[] lines, int next)
    {
        var kind = Enum.Parse<DialogueQuestionKind>(match.Groups["kind"].Value, true);
        DialogueQuestion question = new(kind, line);
        var title = $"**{kind}:**";

        var segments = match.Groups["rest"].Value.Split(['|', '·'], StringSplitOptions.TrimEntries);
        var variable = segments[0].Trim().Trim('`').Trim();
        if (variable.Length > 0) question.Variable = variable;
        else script.Warnings.Add(new DialogueWarning(line, $"The answer isn't stored anywhere: add a variable, like {title} `cave_choice`."));

        foreach (var segment in segments.Skip(1).Where(x => x.Length > 0))
        {
            var lower = segment.ToLowerInvariant();
            if (lower == "cancel")
            {
                question.CanCancel = true;
            }
            else if (kind is DialogueQuestionKind.Number or DialogueQuestionKind.Text && LengthPattern().Match(segment) is { Success: true } length)
            {
                var count = int.Parse(length.Groups["count"].Value, CultureInfo.InvariantCulture);
                var digits = length.Groups["unit"].Value.StartsWith("digit", StringComparison.OrdinalIgnoreCase);
                if (count < 1 || (digits && count > 9)) script.Warnings.Add(new DialogueWarning(line, $"\"{segment}\" is out of range."));
                else if (digits && kind == DialogueQuestionKind.Number) question.Digits = count;
                else if (!digits && kind == DialogueQuestionKind.Text) question.Letters = count;
                else script.Warnings.Add(new DialogueWarning(line, $"{title} doesn't take \"{segment}\"."));
            }
            else if (kind == DialogueQuestionKind.Text && StartsPattern().Match(segment) is { Success: true } starts)
            {
                ParseInline(script, starts.Groups["text"].Value.Trim(), _ => line, question.StartsWith, null);
            }
            else if (kind == DialogueQuestionKind.Item && ItemFilter(lower) is { } filter)
            {
                question.ItemFilter = filter;
            }
            else if (lower is "no face" or "noface")
            {
                question.NoChooser = true;
            }

            // who answers: Tavren (sheepish), **Tavren** *(sheepish)* or {party:2}
            else if (ChooserPattern().Match(segment) is { Success: true } chooser)
            {
                if (question.Chooser is not null) script.Warnings.Add(new DialogueWarning(line, $"{title} has one person answering: \"{segment}\" is ignored."));
                else question.Chooser = ParseSpeaker(script, chooser.Groups["name"].Value, chooser.Groups["face"].Value, line);
            }
            else
            {
                script.Warnings.Add(new DialogueWarning(line, $"{title} doesn't know \"{segment}\"."));
            }
        }

        // the options under a Choose, and anything else after the question
        DialogueOption? option = null;
        var nestedWarned = false;
        var afterWarned = false;
        var listWarned = false;
        for (var i = next; i < lines.Length; i++)
        {
            var number = i + 1;
            var raw = lines[i];
            var text = raw.Trim();
            if (text.Length == 0 || text.StartsWith('>')) continue;

            var indent = raw.Replace("\t", "    ").Length - raw.Replace("\t", "    ").TrimStart().Length;
            var isItem = text.StartsWith("- ") || text == "-";

            // lines nested under an option are the script's replies: they go in that option's Switch case
            if (indent >= 2 && option is not null)
            {
                if (!nestedWarned)
                {
                    script.Warnings.Add(new DialogueWarning(number,
                        $"Lines under option {option.Number} don't play here: put them in case {option.Number} of a Switch on `{question.Variable ?? "the variable"}` after the block."));
                    nestedWarned = true;
                }

                continue;
            }

            if (!isItem)
            {
                if (!afterWarned)
                {
                    script.Warnings.Add(new DialogueWarning(number, "The question ends the block, so nothing after it is shown. Start a new Dialogue block after the Switch."));
                    afterWarned = true;
                }

                continue;
            }

            if (kind != DialogueQuestionKind.Choose)
            {
                if (!listWarned)
                {
                    script.Warnings.Add(new DialogueWarning(number, $"{title} has no options, only **Choose:** does."));
                    listWarned = true;
                }

                continue;
            }

            option = ParseOption(script, text[1..].Trim(), question.Options.Count + 1, number);
            question.Options.Add(option);
            nestedWarned = false;
        }

        if (kind == DialogueQuestionKind.Choose)
        {
            if (question.Options.Count == 0) script.Warnings.Add(new DialogueWarning(line, "**Choose:** has no options: list them under it with -."));
            if (question.Options.Count(x => x.IsDefault) > 1) script.Warnings.Add(new DialogueWarning(line, "Only one option can be the {default}."));
        }

        return question;
    }

    private static DialogueOption ParseOption(DialogueScript script, string text, int number, int line)
    {
        DialogueOption option = new(number, line);

        // the script's form: - ▸ **"A choice."** | `Rusk +3`
        text = text.TrimStart('▸').Trim();
        if (InfluencePattern().Match(text) is { Success: true } influence)
        {
            script.Warnings.Add(new DialogueWarning(line, $"Influence changes aren't part of the option: put a Change Influence action in case {number} of the Switch."));
            text = text[..influence.Index].Trim();
        }

        // {if ...} and {default} belong to the option, not its words
        StringBuilder words = new();
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\\' && i + 1 < text.Length)
            {
                words.Append(text, i, 2);
                i++;
                continue;
            }

            if (text[i] == '{' && MatchBrace(text, i) is var end and >= 0)
            {
                var content = text[(i + 1)..end].Trim();
                if (content.Equals("default", StringComparison.OrdinalIgnoreCase))
                {
                    option.IsDefault = true;
                    i = end;
                    continue;
                }

                if (content.StartsWith("if ", StringComparison.OrdinalIgnoreCase))
                {
                    if (option.Condition is not null) script.Warnings.Add(new DialogueWarning(line, "An option has one {if ...}: the second is ignored."));
                    else ParseCondition(script, option, content[3..].Trim(), line);
                    i = end;
                    continue;
                }
            }

            words.Append(text[i]);
        }

        text = words.ToString().Trim();

        // a whole option in bold is the script's way of marking what Tavren says, not styling
        if (text.Length > 4 && text.StartsWith("**") && text.EndsWith("**") && !text[2..^2].Contains("**")) text = text[2..^2].Trim();

        ParseInline(script, text, _ => line, option.Runs, null);
        option.Label = PlainText(option.Runs);
        if (option.Label.Length == 0) script.Warnings.Add(new DialogueWarning(line, $"Option {number} has no text."));
        else if (option.Label.Length > LongOption) script.Warnings.Add(new DialogueWarning(line, $"Option {number} is long: a line of dialogue usually belongs before the question."));
        return option;
    }

    private static void ParseCondition(DialogueScript script, DialogueOption option, string content, int line)
    {
        var parts = SplitTopLevel(content, ',');
        var expression = parts[0].Trim();
        foreach (var flag in parts.Skip(1).Select(x => x.Trim()).Where(x => x.Length > 0))
        {
            if (flag.Equals("grey", StringComparison.OrdinalIgnoreCase) || flag.Equals("gray", StringComparison.OrdinalIgnoreCase)) option.Grey = true;
            else script.Warnings.Add(new DialogueWarning(line, $"{{if}} doesn't know \"{flag}\" (only grey)."));
        }

        var negate = false;
        if (expression.StartsWith("not ", StringComparison.OrdinalIgnoreCase))
        {
            negate = true;
            expression = expression[4..].Trim();
        }

        string? op = null;
        string? value = null;
        var left = expression;
        if (ComparisonPattern().Match(expression) is { Success: true } comparison)
        {
            left = comparison.Groups["left"].Value.Trim();
            op = comparison.Groups["op"].Value == "=" ? "==" : comparison.Groups["op"].Value;
            value = comparison.Groups["right"].Value.Trim();
        }

        if (left.Length == 0)
        {
            script.Warnings.Add(new DialogueWarning(line, "{if} needs a condition, like {if seen_noise}."));
            return;
        }

        // a bare name is a switch, or a variable when it's compared ({if chapter >= 5})
        var word = left.Split('.', ':')[0];
        var tag = left.Contains(':') || DialogueTag.PlainKinds.Contains(word)
            ? ParseTag(script, left, line)
            : new DialogueTag(op is null ? DialogueTag.Switch : DialogueTag.Var, left, null, null, [], left, line);
        if (tag is null) return;

        option.Condition = new DialogueCondition(negate, tag, op, value, $"{{if {content}}}");
    }

    private static DialogueItemFilter? ItemFilter(string word) => word switch
    {
        "consumable" or "consumables" => DialogueItemFilter.Consumables,
        "ingredient" or "ingredients" => DialogueItemFilter.Ingredients,
        "material" or "materials" => DialogueItemFilter.Materials,
        "equipment" => DialogueItemFilter.Equipment,
        "all" => DialogueItemFilter.All,
        _ => null
    };

    #endregion

    #region Inline text

    // text with **bold**, *italic*, ==highlight==, {tags} and line breaks, into runs
    private static void ParseInline(DialogueScript script, string text, Func<int, int> lineAt, List<DialogueRun> runs, DialogueBox? box)
    {
        bool bold = false, italic = false, highlight = false;
        int boldLine = 0, italicLine = 0, highlightLine = 0;
        Stack<(string Color, int Line)> colors = new();
        Stack<(DialogueTextSize Size, int Line)> sizes = new();
        Stack<(DialogueTextSpeed Speed, int Line)> speeds = new();
        StringBuilder buffer = new();

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            var next = i + 1 < text.Length ? text[i + 1] : '\0';

            if (c == '\\' && next is not ('\0' or '\n'))
            {
                buffer.Append(next);
                i++;
                continue;
            }

            switch (c)
            {
                case '\n':
                    FlushText();
                    Add(new DialogueRun(DialogueRunKind.LineBreak, Style()));
                    continue;
                case '*' when next == '*':
                    FlushText();
                    bold = !bold;
                    boldLine = lineAt(i);
                    i++;
                    continue;
                case '*':
                    FlushText();
                    italic = !italic;
                    italicLine = lineAt(i);
                    continue;
                case '=' when next == '=':
                    FlushText();
                    highlight = !highlight;
                    highlightLine = lineAt(i);
                    i++;
                    continue;
                case '{':
                    var end = MatchBrace(text, i);
                    if (end < 0)
                    {
                        script.Warnings.Add(new DialogueWarning(lineAt(i), "A { has no closing }."));
                        buffer.Append(c);
                        continue;
                    }

                    FlushText();
                    var content = text[(i + 1)..end];
                    Tag(content, lineAt(i));

                    // a face shows nothing itself, so with a space on both sides only one of them is kept
                    var spaced = i == 0 || char.IsWhiteSpace(text[i - 1]);
                    i = end;
                    if (spaced && content.TrimStart().StartsWith("face:", StringComparison.OrdinalIgnoreCase) && i + 1 < text.Length && text[i + 1] == ' ') i++;
                    continue;
            }

            buffer.Append(c);
        }

        FlushText();
        if (bold) script.Warnings.Add(new DialogueWarning(boldLine, "A ** has no closing **."));
        if (italic) script.Warnings.Add(new DialogueWarning(italicLine, "A * has no closing * (write \\* for a plain asterisk)."));
        if (highlight) script.Warnings.Add(new DialogueWarning(highlightLine, "A == has no closing ==."));
        foreach (var (color, line) in colors) script.Warnings.Add(new DialogueWarning(line, $"{{color:{color}}} has no {{/color}}."));
        foreach (var (size, line) in sizes) script.Warnings.Add(new DialogueWarning(line, $"{{{size.ToString().ToLowerInvariant()}}} has no {{/{size.ToString().ToLowerInvariant()}}}."));
        foreach (var (speed, line) in speeds) script.Warnings.Add(new DialogueWarning(line, $"{{{speed.ToString().ToLowerInvariant()}}} has no {{/{speed.ToString().ToLowerInvariant()}}}."));
        return;

        DialogueTextStyle Style() => new(
            bold,
            italic,
            highlight,
            colors.Count > 0 ? colors.Peek().Color : null,
            sizes.Count > 0 ? sizes.Peek().Size : DialogueTextSize.Normal,
            speeds.Count > 0 ? speeds.Peek().Speed : DialogueTextSpeed.Normal);

        void FlushText()
        {
            if (buffer.Length == 0) return;
            Add(new DialogueRun(DialogueRunKind.Text, Style(), buffer.ToString()));
            buffer.Clear();
        }

        // text next to text in the same style joins into one run
        void Add(DialogueRun run)
        {
            if (run.Kind == DialogueRunKind.Text && runs.Count > 0 && runs[^1] is { Kind: DialogueRunKind.Text } last && last.Style == run.Style)
            {
                runs[^1] = last with { Text = last.Text + run.Text };
                return;
            }

            runs.Add(run);
        }

        void Tag(string content, int line)
        {
            var word = content.Trim();
            var lower = word.ToLowerInvariant();
            switch (lower)
            {
                case "big":
                    sizes.Push((DialogueTextSize.Big, line));
                    return;
                case "small":
                    sizes.Push((DialogueTextSize.Small, line));
                    return;
                case "slow":
                    speeds.Push((DialogueTextSpeed.Slow, line));
                    return;
                case "fast":
                    speeds.Push((DialogueTextSpeed.Fast, line));
                    return;
                case "/big" or "/small":
                    if (!sizes.TryPop(out _)) script.Warnings.Add(new DialogueWarning(line, $"{{{word}}} has nothing to close."));
                    return;
                case "/slow" or "/fast":
                    if (!speeds.TryPop(out _)) script.Warnings.Add(new DialogueWarning(line, $"{{{word}}} has nothing to close."));
                    return;
                case "/color":
                    if (!colors.TryPop(out _)) script.Warnings.Add(new DialogueWarning(line, "{/color} has nothing to close."));
                    return;
                case "color":
                    script.Warnings.Add(new DialogueWarning(line, "{color} needs a colour name, like {color:gold}."));
                    return;
                case "pause":
                    Add(new DialogueRun(DialogueRunKind.Pause, Style(), Seconds: DefaultPause));
                    return;
                case "wait":
                    Add(new DialogueRun(DialogueRunKind.Wait, Style()));
                    return;
                case "face":
                    script.Warnings.Add(new DialogueWarning(line, "{face} needs a face, like {face:happy}."));
                    return;
                case "auto":
                    if (box is not null) box.Auto = true;
                    else script.Warnings.Add(new DialogueWarning(line, "{auto} only works in a line's text."));
                    return;
                case "default":
                    script.Warnings.Add(new DialogueWarning(line, "{default} only works on a **Choose:** option."));
                    return;
            }

            if (lower.StartsWith("color:"))
            {
                var color = word[6..].Trim();
                if (color.Length == 0) script.Warnings.Add(new DialogueWarning(line, "{color} needs a colour name, like {color:gold}."));
                else colors.Push((color, line));
                return;
            }

            if (lower.StartsWith("face:"))
            {
                var face = word[5..].Trim();
                if (face.Length == 0) script.Warnings.Add(new DialogueWarning(line, "{face} needs a face, like {face:happy}."));
                else if (box is null) script.Warnings.Add(new DialogueWarning(line, "{face:...} only works in a line's text."));
                else if (box.Speaker is null) script.Warnings.Add(new DialogueWarning(line, $"{{{word}}}: narration has no speaker, so there's no face to change."));
                else if (int.TryParse(face, out var number) && number < 1) script.Warnings.Add(new DialogueWarning(line, "Face numbers start at 1."));
                else Add(new DialogueRun(DialogueRunKind.Face, Style(), face, Line: line));
                return;
            }

            if (lower.StartsWith("pause:"))
            {
                if (double.TryParse(word[6..].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) && seconds >= 0)
                {
                    Add(new DialogueRun(DialogueRunKind.Pause, Style(), Seconds: seconds));
                }
                else
                {
                    script.Warnings.Add(new DialogueWarning(line, $"{{{word}}}: the pause is a number of seconds, like {{pause:1.5}}."));
                }

                return;
            }

            if (lower.StartsWith("if ") || lower == "if")
            {
                script.Warnings.Add(new DialogueWarning(line, "{if ...} only works on a **Choose:** option. Use an If (Branch) action for lines."));
                return;
            }

            if (lower.StartsWith("voice:"))
            {
                script.Warnings.Add(new DialogueWarning(line, "Voice clips aren't supported yet."));
                return;
            }

            if (ParseTag(script, word, line) is { } tag) Add(new DialogueRun(DialogueRunKind.Value, Style(), Tag: tag));
        }
    }

    #endregion

    #region Tags

    // kind:name.property|option|option, or a name alone for an actor ({Rusk})
    private static DialogueTag? ParseTag(DialogueScript script, string content, int line)
    {
        var raw = $"{{{content}}}";
        var parts = SplitTopLevel(content, '|');
        var head = parts[0].Trim();
        var options = parts.Skip(1).Select(x => x.Trim()).ToList();

        if (head.Length == 0)
        {
            script.Warnings.Add(new DialogueWarning(line, "{} is empty."));
            return null;
        }

        string kind;
        string? argument;
        string? property = null;
        var colon = IndexOfTopLevel(head, ':');
        if (colon >= 0)
        {
            kind = head[..colon].Trim().ToLowerInvariant();
            argument = head[(colon + 1)..].Trim();
            if (!DialogueTag.IsKind(kind))
            {
                script.Warnings.Add(new DialogueWarning(line, $"{raw}: there's no tag called \"{kind}\"."));
                return null;
            }

            if (DialogueTag.PlainKinds.Contains(kind))
            {
                script.Warnings.Add(new DialogueWarning(line, $"{raw}: {{{kind}}} is written on its own."));
                return null;
            }
        }
        else
        {
            var dot = head.IndexOf('.');
            var word = (dot >= 0 ? head[..dot] : head).Trim();
            if (DialogueTag.PlainKinds.Contains(word))
            {
                kind = word.ToLowerInvariant();
                argument = null;
                if (dot >= 0) property = head[(dot + 1)..].Trim();
            }
            else if (DialogueTag.NamedKinds.Contains(head))
            {
                script.Warnings.Add(new DialogueWarning(line, $"{raw} needs a name, like {{{head.ToLowerInvariant()}:name}}."));
                return null;
            }
            else if (char.IsLower(head[0]))
            {
                // {Rusk} is an actor, a lower-case word is more likely a misspelt tag
                script.Warnings.Add(new DialogueWarning(line, $"{raw}: there's no tag called \"{head}\"."));
                return null;
            }
            else
            {
                kind = DialogueTag.Actor;
                argument = head;
            }
        }

        string? name = null;
        DialogueTag? nameTag = null;
        if (argument is not null)
        {
            if (argument.StartsWith('{'))
            {
                var end = MatchBrace(argument, 0);
                if (end < 0)
                {
                    script.Warnings.Add(new DialogueWarning(line, $"{raw}: a {{ has no closing }}."));
                    return null;
                }

                nameTag = ParseTag(script, argument[1..end], line);
                if (nameTag is null) return null;

                var rest = argument[(end + 1)..].Trim();
                if (rest.StartsWith('.')) property = rest[1..].Trim();
                else if (rest.Length > 0) script.Warnings.Add(new DialogueWarning(line, $"{raw}: \"{rest}\" after the inner tag is ignored."));
            }
            else
            {
                var dot = argument.LastIndexOf('.');
                if (DialogueTag.PropertyKinds.Contains(kind) && dot > 0 && dot < argument.Length - 1 && argument[(dot + 1)..].All(char.IsLetter))
                {
                    property = argument[(dot + 1)..];
                    name = argument[..dot].Trim();
                }
                else
                {
                    name = argument;
                }

                if (name.Length == 0)
                {
                    script.Warnings.Add(new DialogueWarning(line, $"{raw} needs a name after the colon."));
                    return null;
                }
            }
        }

        if (property is not null)
        {
            property = property.ToLowerInvariant();
            if (property.Length == 0 || !DialogueTag.PropertyKinds.Contains(kind))
            {
                script.Warnings.Add(new DialogueWarning(line, $"{raw}: {{{kind}}} has no .{property}."));
                property = null;
            }
            else if (kind == DialogueTag.Item && property != "count")
            {
                script.Warnings.Add(new DialogueWarning(line, $"{raw}: items only have .count."));
                property = null;
            }
            else if (kind == DialogueTag.Received && property is not ("amount" or "count"))
            {
                script.Warnings.Add(new DialogueWarning(line, $"{raw}: {{received}} only has .amount and .count."));
                property = null;
            }
        }

        var allowed = kind == DialogueTag.Switch ? 2 : 1;
        if (options.Count > allowed)
        {
            script.Warnings.Add(new DialogueWarning(line, kind == DialogueTag.Switch
                ? $"{raw}: a switch takes two words, for on and off."
                : $"{raw}: only one fallback after |."));
        }

        return new DialogueTag(kind, name, nameTag, property, options, raw, line);
    }

    // the index of the } that closes the { at start, or -1 (a tag never runs past the end of a line)
    private static int MatchBrace(string text, int start)
    {
        var depth = 0;
        for (var i = start; i < text.Length; i++)
        {
            switch (text[i])
            {
                case '\n':
                    return -1;
                case '{':
                    depth++;
                    break;
                case '}':
                    depth--;
                    if (depth == 0) return i;
                    break;
            }
        }

        return -1;
    }

    private static List<string> SplitTopLevel(string text, char separator)
    {
        List<string> parts = [];
        var depth = 0;
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '{') depth++;
            else if (text[i] == '}') depth--;
            else if (text[i] == separator && depth == 0)
            {
                parts.Add(text[start..i]);
                start = i + 1;
            }
        }

        parts.Add(text[start..]);
        return parts;
    }

    private static int IndexOfTopLevel(string text, char value)
    {
        var depth = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '{') depth++;
            else if (text[i] == '}') depth--;
            else if (text[i] == value && depth == 0) return i;
        }

        return -1;
    }

    // the markdown line a character of a paragraph's text came from
    private static Func<int, int> LineAt(List<(int Start, int Line)> starts) => index =>
    {
        var line = starts[0].Line;
        foreach (var (start, number) in starts)
        {
            if (start > index) break;
            line = number;
        }

        return line;
    };

    #endregion
}
