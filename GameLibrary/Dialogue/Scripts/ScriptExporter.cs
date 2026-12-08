using System.Text;
using System.Text.RegularExpressions;
using GameLibrary.Enumerations;
using GameLibrary.Models.Actions;
using GameLibrary.Models.Conditions;
using GameLibrary.Models.Conversations;
using GameLibrary.Models.Fighter;

namespace GameLibrary.Dialogue.Scripts;

/// <summary>
/// Writes conversations out as a talk script (DialogueSystem.md section 7, Export Script), in the words the importer
/// reads back, so a talk edited in the editor can go out for rewriting and come back in. Every talk is written as a
/// `## Title` with its key and settings: whatever a script can't say (an item check, a battle, a screen effect) is
/// written as a `>` note and listed in Problems, since importing the script again would leave it out.
/// </summary>
public sealed partial class ScriptExporter(ScriptContext context)
{
    #region Fields

    private readonly List<string> _problems = [];
    private string _key = string.Empty;

    #endregion

    #region Properties

    // what the last export couldn't write, each with the talk it's in
    public IReadOnlyList<string> Problems => _problems;

    #endregion

    #region Methods

    // a whole file: titled after the owner most of the talks share (or as skits), whose name those talks then leave
    // out; the rest say their own owner, or none for a scene
    public string Export(IReadOnlyList<Conversation> talks)
    {
        _problems.Clear();

        var skits = talks.Count > 0 && talks.All(x => x.Kind == ConversationKind.Skit);
        var most = talks.Where(x => x.Owner is not null).GroupBy(x => x.Owner).OrderByDescending(x => x.Count()).FirstOrDefault()?.Key;
        var owner = skits ? null : context.Actor(most);

        var text = new StringBuilder();
        text.Append(skits ? "# Skits" : owner is not null ? $"# {owner.Name}: Talks" : "# Talks").Append("\n\n");
        text.Append("> Exported from the editor. Format: see PartyTalk.md section 5.\n");
        foreach (var talk in talks)
        {
            text.Append("\n---\n\n");
            Write(text, talk, skits ? ConversationKind.Skit : ConversationKind.Story, skits ? null : owner);
        }
        return text.ToString();
    }

    // one talk on its own, with every setting written out: used to compare two versions of a talk line by line
    public string ExportOne(Conversation talk)
    {
        _problems.Clear();
        var text = new StringBuilder();
        Write(text, talk, null, null);
        return text.ToString();
    }

    #endregion

    #region Talks

    // defaultKind and fileOwner are what the file's title already says, so the talk only writes them when it differs
    private void Write(StringBuilder text, Conversation talk, ConversationKind? defaultKind, Fighter? fileOwner)
    {
        _key = talk.Key;
        text.Append($"## {(talk.Title.Length > 0 ? talk.Title : talk.Key)}\n\n`{talk.Key}`\n\n");

        List<string> settings = [];
        if (defaultKind != talk.Kind) settings.Add($"**Kind:** {talk.Kind}");
        if (talk.Owner != fileOwner?.Guid || fileOwner is null)
        {
            if (talk.Owner is { } id) settings.Add($"**Owner:** {context.ActorName(id, null)}");
            else if (fileOwner is not null || defaultKind is null) settings.Add("**Owner:** none");
        }

        List<string> when = [];
        var people = talk.Participants.Where(x => x != talk.Owner).Select(x => context.ActorName(x, null)).ToList();
        if (!talk.FixedOrder && people.Count > 0) when.Add($"in party {string.Join(", ", people)}");
        if (talk.Where.Mode != LocationRuleMode.Anywhere)
        {
            when.AddRange(talk.Where.Tags.Select(x => (talk.Where.Mode == LocationRuleMode.NeverAt ? "not place " : "place ") + x));
        }
        when.AddRange(Clauses(talk.Conditions, "When"));
        if (when.Count > 0) settings.Add($"**When:** {string.Join(", ", when)}");

        if (Clauses(talk.ExpiryConditions, "Until") is { Count: > 0 } until) settings.Add($"**Until:** {string.Join(", ", until)}");
        if (Clauses(talk.Requirement, "Needs") is { Count: > 0 } needs) settings.Add($"**Needs:** {string.Join(", ", needs)}");

        if (talk.RefuseActions is [DialogueAction { Script: var refusal }] && !refusal.Contains('\n')) settings.Add($"**If refused:** {refusal}");
        else if (talk.RefuseActions.Count > 0) Problem("its refusal is more than one line, so it's only in the editor", "If refused: (more than one line, kept in the editor)", settings);

        if (talk.FixedOrder)
        {
            var stage = talk.Participants.Select(x => context.ActorName(x, null)).ToList();
            if (talk.Owner is { } first && !talk.Participants.Contains(first)) stage.Insert(0, context.ActorName(first, null));
            settings.Add($"**Stage:** {string.Join(", ", stage)}");
        }

        var priority = talk.Kind == ConversationKind.Quest ? 5 : 0;
        if (talk.Priority != priority) settings.Add($"**Priority:** {talk.Priority}");
        if (talk.Repeatable) settings.Add("**Repeatable:** yes");
        if (talk.Mandatory) settings.Add("**Mandatory:** yes");
        if (talk.PromptTitle.Length > 0) settings.Add($"**Prompt:** {talk.PromptTitle}");
        if (talk.Waits != 0) settings.Add($"**Waits:** {talk.Waits}");

        if (settings.Count > 0)
        {
            foreach (var setting in settings) text.Append("> ").Append(setting).Append("  \n");
            text.Append('\n');
        }

        List<(int Depth, string Text)> lines = [];
        Body(talk.Actions, 0, lines);
        for (var i = 0; i < lines.Count; i++)
        {
            var (depth, line) = lines[i];
            if (depth == 0)
            {
                // a paragraph at the top has a blank line before it, unless it's a note following a note
                if (i > 0 && !(line.StartsWith('>') && lines[i - 1].Text.StartsWith('>'))) text.Append('\n');
                text.Append(line).Append('\n');
                continue;
            }

            if (i > 0 && lines[i - 1].Depth == 0) text.Append('\n');
            var indent = new string(' ', (depth - 1) * 2);
            var parts = line.Split('\n');
            text.Append(indent).Append("- ").Append(parts[0]).Append('\n');
            foreach (var part in parts.Skip(1)) text.Append(indent).Append("  ").Append(part).Append('\n');
        }
    }

    private List<string> Clauses(IEnumerable<Condition> conditions, string label)
    {
        List<ScriptClause> clauses = [];
        foreach (var condition in conditions)
        {
            if (ScriptClauses.FromCondition(condition, context) is { } clause) clauses.Add(clause);
            else _problems.Add($"{_key}: its {label} condition \"{condition}\" can't be written in a script, so it's only in the editor.");
        }
        return ScriptClauses.WriteList(clauses, context);
    }

    #endregion

    #region The Body

    // the actions as script lines, each at its depth: 0 is a paragraph, 1 and deeper are list items
    private void Body(IList<PageAction> actions, int depth, List<(int Depth, string Text)> lines)
    {
        for (var i = 0; i < actions.Count; i++)
        {
            switch (actions[i])
            {
                case DialogueAction dialogue:
                    // a choice with a Switch after it writes its options with what each one plays under it
                    var next = i + 1 < actions.Count ? actions[i + 1] as SwitchAction : null;
                    if (Dialogue(dialogue, next, depth, lines)) i++;
                    break;

                case ChangeInfluenceAction:
                    List<ChangeInfluenceAction> changes = [];
                    while (i < actions.Count && actions[i] is ChangeInfluenceAction change)
                    {
                        changes.Add(change);
                        i++;
                    }
                    i--;
                    var code = $"`{Influence(changes)}`";
                    // after a spoken line it goes on the end of that line, the way scripts write it
                    if (lines.Count > 0 && lines[^1].Depth == depth && IsLine(lines[^1].Text)) lines[^1] = (depth, $"{lines[^1].Text} · {code}");
                    else lines.Add((depth, code));
                    break;

                case FlowAction flow:
                    List<string> sets = [];
                    List<string> clears = [];
                    while (i < actions.Count && actions[i] is FlowAction step && Flag(step) is { } flag)
                    {
                        (flag.Clears ? clears : sets).Add($"`{flag.Text}`");
                        i++;
                    }
                    if (sets.Count + clears.Count == 0)
                    {
                        Kept(flow, depth, lines);
                        break;
                    }
                    i--;
                    if (sets.Count > 0) lines.Add((depth, $"**Sets:** {string.Join(", ", sets)}"));
                    if (clears.Count > 0) lines.Add((depth, $"**Clears:** {string.Join(", ", clears)}"));
                    break;

                case BranchAction branch:
                    If(branch, depth, lines);
                    break;

                case PlayConversationAction { FirstMatching: true } play:
                    lines.Add((depth, $"**Play first of:** {string.Join(", ", play.Keys.Select(x => $"`{x}`"))}"));
                    break;

                case PlayConversationAction { Key: { Length: > 0 } key }:
                    lines.Add((depth, $"**Play:** `{key}`"));
                    break;

                case RandomLineAction random:
                    lines.Add((depth, "**One of:**"));
                    foreach (var line in random.Lines)
                    {
                        var when = line.Condition is null ? "any time"
                            : ScriptClauses.FromCondition(line.Condition, context) is { } clause ? $"when {ScriptClauses.Write(clause, context)}"
                            : Unwritable(line.Condition);
                        lines.Add((depth + 1, $"▸ {when}"));
                        Body(line.Actions, depth + 2, lines);
                    }
                    break;

                default:
                    Kept(actions[i], depth, lines);
                    break;
            }
        }
    }

    // a block's paragraphs; true when it ends in a choice whose Switch was written with it
    private bool Dialogue(DialogueAction dialogue, SwitchAction? cases, int depth, List<(int Depth, string Text)> lines)
    {
        var paragraphs = Paragraphs(dialogue.Script);
        var question = paragraphs.Count > 0 && Choose().Match(paragraphs[^1][0]) is { Success: true } match ? match : null;
        var variable = question?.Groups[1].Value;
        var together = question is not null && cases is not null && cases.Variable == variable;

        var body = question is null ? paragraphs : paragraphs[..^1];
        foreach (var paragraph in body) lines.Add((depth, string.Join("\n", paragraph)));
        if (question is null) return false;

        lines.Add((depth, paragraphs[^1][0]));
        var options = paragraphs[^1].Skip(1).ToList();
        for (var number = 1; number <= options.Count; number++)
        {
            var option = OptionMark().Replace(options[number - 1], string.Empty);
            var item = together ? cases!.Cases.FirstOrDefault(x => x.Values.Any(v => v.Trim() == number.ToString())) : null;
            var actions = item?.Actions.ToList() ?? [];

            var changes = actions.TakeWhile(x => x is ChangeInfluenceAction).Cast<ChangeInfluenceAction>().ToList();
            lines.Add((depth + 1, changes.Count > 0 ? $"▸ {option} · `{Influence(changes)}`" : $"▸ {option}"));
            Body(actions.Skip(changes.Count).ToList(), depth + 2, lines);
        }

        if (together)
        {
            var written = Enumerable.Range(1, options.Count).Select(x => x.ToString()).ToHashSet();
            if (cases!.Cases.Any(x => x.Values.Any(v => !written.Contains(v.Trim()))) || cases.HasOtherwise)
            {
                Problem($"the Switch on {variable} has cases that aren't options, so they're only in the editor", $"Kept in the editor: the other cases of Switch {variable}", depth, lines);
            }
        }
        return together;
    }

    // "**If** A and B:" for an If whose only action is another If, when neither has an Otherwise
    private void If(BranchAction branch, int depth, List<(int Depth, string Text)> lines)
    {
        List<string> parts = [];
        var inner = branch;
        while (true)
        {
            if (ScriptClauses.FromBranch(inner, context) is not { } clause)
            {
                Kept(inner, depth, lines);
                return;
            }
            parts.Add(ScriptClauses.Write(clause, context));
            if (inner.ElseBranch || inner.BranchActions is not [BranchAction { ElseBranch: false } child] || ScriptClauses.FromBranch(child, context) is null) break;
            inner = child;
        }

        lines.Add((depth, $"**If** {string.Join(" and ", parts)}:"));
        Body(inner.BranchActions, depth + 1, lines);
        if (!branch.ElseBranch) return;

        if (!ReferenceEquals(inner, branch)) _problems.Add($"{_key}: an If with \"and\" has an Otherwise, which is written for the first part only.");
        lines.Add((depth, "**Otherwise:**"));
        Body(branch.ElseActions, depth + 1, lines);
    }

    #endregion

    #region Helpers

    private void Kept(PageAction action, int depth, List<(int Depth, string Text)> lines)
    {
        var name = action.ToString().Split('\n')[0];
        Problem($"\"{name}\" can't be written in a script, so it's only in the editor", $"Kept in the editor: {name}", depth, lines);
    }

    private void Problem(string problem, string note, int depth, List<(int Depth, string Text)> lines)
    {
        _problems.Add($"{_key}: {problem}.");
        lines.Add((depth, $"> {note}"));
    }

    private void Problem(string problem, string note, List<string> settings)
    {
        _problems.Add($"{_key}: {problem}.");
        settings.Add(note);
    }

    private string Unwritable(Condition condition)
    {
        _problems.Add($"{_key}: a random line's condition \"{condition}\" can't be written in a script.");
        return "any time";
    }

    private string Influence(IEnumerable<ChangeInfluenceAction> changes) =>
        string.Join(", ", changes.Select(x => $"{context.ActorName(x.ActorId, x.ActorName)} {(x.Amount >= 0 ? "+" : "-")}{Math.Abs(x.Amount)}"));

    private static (bool Clears, string Text)? Flag(FlowAction flow) => flow.ConditionType switch
    {
        FlowConditionType.Switch when flow.SwitchName is { Length: > 0 } name => (!flow.SwitchValue, name),
        FlowConditionType.Variable when flow.VariableName is { Length: > 0 } name => (false, $"{name} = {flow.VariableValue}"),
        _ => null
    };

    // spoken lines, narration and stage directions take influence on their end; structure lines don't
    private static bool IsLine(string text) => !text.StartsWith("**If**") && !text.StartsWith("**Choose") && !text.StartsWith("**Sets") &&
                                               !text.StartsWith("**Clears") && !text.StartsWith("**Play") && !text.StartsWith("**One of") &&
                                               !text.StartsWith("**Otherwise") && !text.StartsWith('>') && !text.StartsWith('`') && text != "---";

    // a block's paragraphs, each its lines; the question's options are in its paragraph after the question line
    private static List<List<string>> Paragraphs(string script)
    {
        List<List<string>> paragraphs = [];
        List<string>? current = null;
        foreach (var line in script.Replace("\r\n", "\n").Split('\n'))
        {
            if (line.Trim().Length == 0)
            {
                current = null;
                continue;
            }
            if (current is null)
            {
                current = [];
                paragraphs.Add(current);
            }
            current.Add(line.TrimEnd());
        }

        // options written after a blank line still belong to the question
        for (var i = paragraphs.Count - 1; i > 0; i--)
        {
            if (paragraphs[i].All(x => x.TrimStart().StartsWith("- ")) && (Choose().IsMatch(paragraphs[i - 1][0]) || paragraphs[i - 1].Skip(1).All(x => x.TrimStart().StartsWith("- "))))
            {
                paragraphs[i - 1].AddRange(paragraphs[i]);
                paragraphs.RemoveAt(i);
            }
        }
        return paragraphs;
    }

    [GeneratedRegex(@"^\*\*Choose:?\*\*:?\s*`([^`]+)`")]
    private static partial Regex Choose();

    [GeneratedRegex(@"^\s*-\s+(▸\s*)?")]
    private static partial Regex OptionMark();

    #endregion
}
