using System.Text.RegularExpressions;
using GameLibrary.Enumerations;
using GameLibrary.Models.Actions;
using GameLibrary.Models.Conditions;
using GameLibrary.Models.Conversations;
using GameLibrary.Models.Fighter;

namespace GameLibrary.Dialogue.Scripts;

/// <summary>
/// Reads a talk script (PartyTalk.md section 5; DialogueSystem.md section 7, Script import) into conversations.
///
/// The file's title says whose talks they are (`# Rusk: Talks`), or that they're skits (`# Skits`). Each `## Title`
/// with a `key` line under it becomes a talk: its `> **When:**`, `**Until:**`, `**Needs:**`, `**If refused:**` and
/// `**Stage:**` lines its conditions, and its lines Dialogue blocks copied as written. A `**Choose:**` ends its block
/// and is followed by a Switch with a case per option that has lines or influence; `**If** ...:` becomes If actions,
/// `**Sets:**` Set Switch, `` · `Rusk +3` `` Change Influence. The `# Scene Payoffs` section becomes scene talks and
/// `# Idle Lines` the owner's idle talk. Anything it can't read becomes a warning, never a failure, so a half-written
/// script still comes in.
/// </summary>
public sealed partial class ScriptImporter(ScriptContext context)
{
    #region Types

    private enum Section
    {
        Talks,
        Payoffs,
        Idle
    }

    // a line of a talk's body: list items are one deeper per two spaces of indent, plain paragraphs are at 0
    private sealed record Entry(int Depth, string Text, int Line);

    private sealed record Source(string Text, int Line);

    private sealed class Draft(string title, int line)
    {
        public string Title => title;

        public int Line => line;

        public List<Source> Body { get; } = [];

        public List<Draft> Items { get; } = [];
    }

    // a Dialogue block being put together: its paragraphs, each with the file line every one of its lines came from
    private sealed class Block
    {
        public List<List<Source>> Paragraphs { get; } = [];

        public void Add(string text, int line) => Paragraphs.Add([.. text.Split('\n').Select((x, i) => new Source(x, line + i))]);

        public void AddToLast(string text, int line) => Paragraphs[^1].Add(new Source(text, line));
    }

    #endregion

    #region Fields

    private const int QuestPriority = 5;

    private ScriptImport _result = new();
    private readonly Dictionary<DialogueAction, List<int>> _sources = [];
    private readonly List<(string Key, int Line, string? Talk)> _mentionedKeys = [];

    private bool _skits;
    private Fighter? _owner;
    private string _prefix = string.Empty;
    private ConversationKind _sectionKind;
    private string? _key;
    private DialogueStyle _style;
    private int _choices;
    private int _quiet;

    #endregion

    #region Methods

    public ScriptImport Import(string markdown, string fileName)
    {
        _result = new ScriptImport();
        _sources.Clear();
        _mentionedKeys.Clear();
        _skits = false;
        _owner = null;
        _prefix = Slug(Path.GetFileNameWithoutExtension(fileName));
        _sectionKind = ConversationKind.Story;

        var section = Section.Talks;
        var sawTitle = false;
        Draft? talk = null;
        List<Draft> payoffs = [];
        List<Draft> idle = [];

        var lines = markdown.Replace("\r\n", "\n").Split('\n');
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index].Replace("\t", "  ").TrimEnd();
            var number = index + 1;

            if (Heading().Match(line) is { Success: true } heading)
            {
                var level = heading.Groups[1].Length;
                var text = heading.Groups[2].Value.Trim();

                if (level == 1)
                {
                    Finish(talk);
                    talk = null;
                    if (!sawTitle)
                    {
                        sawTitle = true;
                        ReadTitle(text, fileName, number);
                    }
                    // "# Scene Payoffs" and "# Scene: Chapter 7, That Night" hold ### blocks that become scene talks;
                    // each such heading starts its own group, named after it until a note names it better
                    section = text.Contains("payoff", StringComparison.OrdinalIgnoreCase) || text.StartsWith("Scene", StringComparison.OrdinalIgnoreCase) ? Section.Payoffs
                        : text.Contains("idle", StringComparison.OrdinalIgnoreCase) ? Section.Idle
                        : Section.Talks;
                    if (section == Section.Payoffs) payoffs.Add(new Draft(SceneName().Replace(text, string.Empty).Trim(), number));
                    if (section == Section.Talks)
                    {
                        _sectionKind = text.Contains("influence", StringComparison.OrdinalIgnoreCase) ? ConversationKind.Influence : ConversationKind.Story;
                    }
                    continue;
                }

                if (section == Section.Talks && level == 2)
                {
                    Finish(talk);
                    talk = new Draft(text, number);
                    continue;
                }

                if (section == Section.Payoffs)
                {
                    if (payoffs.Count == 0) payoffs.Add(new Draft(string.Empty, number));
                    payoffs[^1].Items.Add(new Draft(text, number));
                    continue;
                }

                if (section == Section.Idle)
                {
                    idle.Add(new Draft(text, number));
                    continue;
                }
            }

            switch (section)
            {
                case Section.Talks when talk is not null:
                    talk.Body.Add(new Source(line, number));
                    break;
                case Section.Talks:
                    // lines outside any talk are only notes, rules and blank lines; anything else would be lost
                    if (line.Trim().Length > 0 && !line.StartsWith('>') && line.Trim() != "---")
                    {
                        _key = null;
                        Warn(number, "This line isn't inside a talk (a ## Title with a `key` under it), so it was left out.");
                    }
                    break;
                case Section.Payoffs when line.StartsWith('>'):
                    // a note starts the next group of payoffs, and says what they're for
                    if (payoffs.Count == 0 || payoffs[^1].Items.Count > 0) payoffs.Add(new Draft(line[1..].Trim(), number));
                    else payoffs[^1] = new Draft(line[1..].Trim(), number);
                    break;
                case Section.Payoffs:
                    if (payoffs.Count > 0 && payoffs[^1].Items.Count > 0) payoffs[^1].Items[^1].Body.Add(new Source(line, number));
                    break;
                case Section.Idle when !line.StartsWith('>'):
                    if (idle.Count > 0) idle[^1].Body.Add(new Source(line, number));
                    break;
            }
        }
        Finish(talk);
        BuildPayoffs(payoffs);
        BuildIdle(idle);
        CheckKeys();

        _result.Notes.Sort((a, b) => a.Line.CompareTo(b.Line));
        return _result;
    }

    #endregion

    #region The File

    private void ReadTitle(string title, string fileName, int line)
    {
        if (title.StartsWith("Skits", StringComparison.OrdinalIgnoreCase))
        {
            _skits = true;
            _prefix = "skit";
            return;
        }

        // a file of talks with different owners, as an export writes it: each talk says its own owner
        if (title.Equals("Talks", StringComparison.OrdinalIgnoreCase)) return;

        var name = title.Split(':')[0].Trim();
        _owner = context.Actor(name) ?? context.Actor(Path.GetFileNameWithoutExtension(fileName));
        if (_owner is null)
        {
            Warn(line, $"There's no actor called \"{name}\", so these talks have no owner and nobody offers them.");
            return;
        }
        _prefix = Slug(_owner.Name);
    }

    #endregion

    #region Talks

    private void Finish(Draft? draft)
    {
        if (draft is null) return;
        _key = null;

        var start = draft.Body.FindIndex(x => x.Text.Trim().Length > 0);
        if (start < 0 || KeyLine().Match(draft.Body[start].Text.Trim()) is not { Success: true } keyLine)
        {
            Warn(draft.Line, $"\"{draft.Title}\" has no `key` line under its title, so it was left out.");
            return;
        }

        var key = keyLine.Groups[1].Value.Trim();
        if (_result.Talks.Any(x => x.Key.Equals(key, StringComparison.OrdinalIgnoreCase)))
        {
            Warn(draft.Body[start].Line, $"`{key}` is used by an earlier talk in this file, so this one was left out.");
            return;
        }

        _key = key;
        _choices = 0;
        _style = _skits ? DialogueStyle.Skit : DialogueStyle.Window;

        var talk = NewTalk(key, draft.Title, _skits ? ConversationKind.Skit : _sectionKind, _skits ? null : _owner);

        // the > lines are its settings and the writer's notes; everything else is the talk
        List<Source> content = [];
        List<(string Label, string Value, int Line)> settings = [];
        var quest = false;
        foreach (var source in draft.Body.Skip(start + 1))
        {
            var text = source.Text.TrimStart();
            if (!text.StartsWith('>'))
            {
                content.Add(source);
                continue;
            }

            var quote = text[1..].Trim();
            if (Setting().Match(quote) is { Success: true } setting) settings.Add((setting.Groups[1].Value.Trim().ToLowerInvariant(), setting.Groups[2].Value.Trim(), source.Line));
            else if (quote.StartsWith("**Quest talk", StringComparison.OrdinalIgnoreCase)) quest = true;
        }

        if (quest && !_skits) talk.Kind = ConversationKind.Quest;
        foreach (var (label, value, line) in settings.OrderBy(x => x.Label is "kind" or "owner" ? 0 : 1)) ApplySetting(talk, label, value, line);
        if (talk.Kind == ConversationKind.Quest && !settings.Any(x => x.Label == "priority")) talk.Priority = QuestPriority;

        var entries = Tokenize(content);
        var at = 0;
        foreach (var action in Sequence(entries, ref at, 0)) talk.Actions.Add(action);
        if (talk.Actions.Count == 0) Warn(draft.Line, "The talk has no lines.");

        Add(talk);
    }

    private void ApplySetting(Conversation talk, string label, string value, int line)
    {
        List<string> problems = [];
        switch (label)
        {
            case "when":
                foreach (var clause in Clauses(ScriptClauses.ParseList(value, context, problems), line))
                {
                    if (clause is { Kind: ClauseKind.InParty, Positive: true, Actor: { } actor })
                    {
                        if (!talk.Participants.Contains(actor)) talk.Participants.Add(actor);
                    }
                    else if (clause.Kind == ClauseKind.Location)
                    {
                        var mode = clause.Positive ? LocationRuleMode.OnlyAt : LocationRuleMode.NeverAt;
                        if (talk.Where.Mode != LocationRuleMode.Anywhere && talk.Where.Mode != mode)
                        {
                            Warn(line, "A talk can be only at some places or never at others, not both: \"" + ScriptClauses.Write(clause, context) + "\" was left out.");
                            continue;
                        }
                        talk.Where.Mode = mode;
                        if (!talk.Where.Tags.Contains(clause.Name, StringComparer.OrdinalIgnoreCase)) talk.Where.Tags.Add(clause.Name);
                    }
                    else talk.Conditions.Add(Condition(clause));
                }
                break;
            case "until":
                foreach (var clause in Clauses(ScriptClauses.ParseList(value, context, problems), line)) talk.ExpiryConditions.Add(Condition(clause));
                break;
            case "needs":
                foreach (var clause in Clauses(ScriptClauses.ParseList(value, context, problems), line)) talk.Requirement.Add(Condition(clause));
                break;
            case "if refused":
                var block = new Block();
                block.Add(value, line);
                Flush(block, talk.RefuseActions);
                break;
            case "stage":
                // the people named, in the order they're named, stand in that order
                var named = StageOrder(value);
                if (named.Count == 0)
                {
                    Warn(line, "**Stage:** doesn't name anyone.");
                    break;
                }
                foreach (var actor in named.AsEnumerable().Reverse())
                {
                    talk.Participants.Remove(actor.Guid);
                    talk.Participants.Insert(0, actor.Guid);
                }
                talk.FixedOrder = true;
                break;
            case "kind":
                if (Enum.TryParse<ConversationKind>(value, true, out var kind)) talk.Kind = kind;
                else Warn(line, $"\"{value}\" isn't a kind of talk (Story, Quest, Influence, Skit, Scene or Idle).");
                break;
            case "owner":
                if (value.Equals("none", StringComparison.OrdinalIgnoreCase) || value.Equals("no one", StringComparison.OrdinalIgnoreCase))
                {
                    if (talk.Owner is { } old) talk.Participants.Remove(old);
                    talk.Owner = null;
                }
                else if (context.Actor(value) is { } owner)
                {
                    if (talk.Owner is { } old) talk.Participants.Remove(old);
                    talk.Owner = owner.Guid;
                    if (!talk.Participants.Contains(owner.Guid)) talk.Participants.Insert(0, owner.Guid);
                }
                else Warn(line, $"There's no actor called \"{value}\".");
                break;
            case "priority":
                if (int.TryParse(value, out var priority)) talk.Priority = priority;
                else Warn(line, $"**Priority:** needs a number, not \"{value}\".");
                break;
            case "waits":
                if (int.TryParse(value.Split(' ')[0], out var waits)) talk.Waits = waits;
                else Warn(line, $"**Waits:** needs a number of seconds, not \"{value}\".");
                break;
            case "repeatable":
                talk.Repeatable = IsYes(value);
                break;
            case "mandatory":
                talk.Mandatory = IsYes(value);
                break;
            case "prompt":
                talk.PromptTitle = value;
                break;
        }
        foreach (var problem in problems) Warn(line, problem);
    }

    private List<Fighter> StageOrder(string text) =>
        [.. StageNames().Matches(text).Select(x => context.Actor(x.Value)).OfType<Fighter>().Distinct()];

    #endregion

    #region The Body

    // the body's lines as entries: a paragraph's lines are one entry, as is a list item with any lines that carry it on
    private static List<Entry> Tokenize(IEnumerable<Source> lines)
    {
        List<Entry> entries = [];
        var joinable = false;
        foreach (var (text, line) in lines)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                joinable = false;
                continue;
            }

            if (ListItem().Match(text) is { Success: true } item)
            {
                entries.Add(new Entry(item.Groups[1].Length / 2 + 1, item.Groups[2].Value.Trim(), line));
                joinable = true;
            }
            else if (joinable && entries.Count > 0) entries[^1] = entries[^1] with { Text = entries[^1].Text + "\n" + text.Trim() };
            else
            {
                entries.Add(new Entry(0, text.Trim(), line));
                joinable = true;
            }
        }
        return entries;
    }

    // the entries at this depth, as actions, stopping at the first one that's shallower
    private List<PageAction> Sequence(List<Entry> entries, ref int i, int depth)
    {
        List<PageAction> actions = [];
        var block = new Block();
        while (i < entries.Count)
        {
            var entry = entries[i];
            if (entry.Depth < depth) break;
            if (entry.Depth > depth) Warn(entry.Line, "This line is indented more than the lines around it.");

            var text = entry.Text;
            if (text.StartsWith('>'))
            {
                // a note for the writer, such as what an export kept in the editor
                i++;
                continue;
            }

            if (Choose().Match(text) is { Success: true } choose)
            {
                i++;
                ReadChoose(choose.Groups[1].Value, entry, entries, ref i, depth, block, actions);
                block = new Block();
                continue;
            }

            if (If().Match(text) is { Success: true } condition)
            {
                Flush(block, actions);
                i++;
                ReadIf(condition.Groups[1].Value, entry, entries, ref i, depth, actions);
                continue;
            }

            if (Otherwise().IsMatch(text))
            {
                Warn(entry.Line, "**Otherwise:** has no **If** just before it, so it was left out.");
                i++;
                Sequence(entries, ref i, depth + 1);
                continue;
            }

            if (Flags().Match(text) is { Success: true } flags)
            {
                Flush(block, actions);
                i++;
                ReadFlags(flags.Groups[1].Value.Equals("Clears", StringComparison.OrdinalIgnoreCase), flags.Groups[2].Value, entry.Line, actions);
                continue;
            }

            if (Play().Match(text) is { Success: true } play)
            {
                Flush(block, actions);
                i++;
                ReadPlay(play.Groups[1].Success, play.Groups[2].Value, entry.Line, actions);
                continue;
            }

            if (OneOf().IsMatch(text))
            {
                Flush(block, actions);
                i++;
                ReadOneOf(entry, entries, ref i, depth, actions);
                continue;
            }

            if (InfluenceOnly().Match(text) is { Success: true } only)
            {
                Flush(block, actions);
                actions.AddRange(Changes(only.Groups[1].Value, entry.Line));
                i++;
                continue;
            }

            // a line: anything to do with influence after it ends the block there, so the change comes after the line
            var (line, influence) = SplitInfluence(text);
            block.Add(line, entry.Line);
            if (influence is not null)
            {
                Flush(block, actions);
                actions.AddRange(Changes(influence, entry.Line));
            }
            i++;
        }
        Flush(block, actions);
        return actions;
    }

    private void ReadChoose(string header, Entry entry, List<Entry> entries, ref int i, int depth, Block block, List<PageAction> actions)
    {
        string variable;
        string rest;
        if (VariableFirst().Match(header) is { Success: true } named)
        {
            variable = named.Groups[1].Value.Trim();
            rest = named.Groups[2].Value.Trim();
        }
        else
        {
            _choices++;
            variable = _choices == 1 ? $"{_key}_choice" : $"{_key}_choice_{_choices}";
            rest = header.Trim();
        }

        List<(string Line, string Label, List<PageAction> Actions, int Source)> options = [];
        while (i < entries.Count && entries[i].Depth == depth + 1)
        {
            var option = entries[i];
            i++;

            var text = option.Text.Trim();
            var arrow = text.StartsWith('▸');
            if (arrow) text = text[1..].Trim();
            var (words, influence) = SplitInfluence(text);

            List<PageAction> chosen = [];
            if (influence is not null) chosen.AddRange(Changes(influence, option.Line));
            chosen.AddRange(Sequence(entries, ref i, depth + 2));
            options.Add(((arrow ? "- ▸ " : "- ") + words, Label(words), chosen, option.Line));
        }
        if (options.Count == 0) Warn(entry.Line, "**Choose:** has no options under it.");

        block.Add($"**Choose:** `{variable}`" + (rest.Length > 0 ? " " + rest : string.Empty), entry.Line);
        foreach (var option in options) block.AddToLast(option.Line, option.Source);
        Flush(block, actions);

        if (options.All(x => x.Actions.Count == 0)) return;

        var cases = new SwitchAction { Variable = variable };
        for (var number = 0; number < options.Count; number++)
        {
            if (options[number].Actions.Count == 0) continue;

            var item = new SwitchCase { Label = options[number].Label };
            item.Values.Add((number + 1).ToString());
            foreach (var action in options[number].Actions) item.Actions.Add(action);
            cases.Cases.Add(item);
        }
        actions.Add(cases);
    }

    // "**If** A and B:" is an If inside an If; an **Otherwise:** under it plays when either fails, so each level has it
    private void ReadIf(string text, Entry entry, List<Entry> entries, ref int i, int depth, List<PageAction> actions)
    {
        List<string> problems = [];
        var clauses = Clauses(ScriptClauses.ParseAll(text.Trim().TrimEnd(':').Trim(), context, problems), entry.Line);
        foreach (var problem in problems) Warn(entry.Line, problem);
        if (clauses.Count == 0)
        {
            Warn(entry.Line, "The lines under this **If** never play until its condition is fixed.");
            clauses = [new ScriptClause(ClauseKind.Switch, "unreadable_if_condition")];
        }

        var inside = Sequence(entries, ref i, depth + 1);
        if (inside.Count == 0) Warn(entry.Line, "**If** has nothing under it.");

        var hasOtherwise = i < entries.Count && entries[i].Depth == depth && Otherwise().IsMatch(entries[i].Text);
        var otherwiseStart = hasOtherwise ? i + 1 : i;
        var afterChoices = _choices;

        BranchAction? outer = null;
        BranchAction? parent = null;
        var end = otherwiseStart;
        for (var level = 0; level < clauses.Count; level++)
        {
            var branch = ScriptClauses.ToBranch(clauses[level]);
            if (level == clauses.Count - 1) foreach (var action in inside) branch.BranchActions.Add(action);

            if (hasOtherwise)
            {
                // each level reads the Otherwise's lines again, quietly after the first, so each has its own copy
                var at = otherwiseStart;
                _choices = afterChoices;
                if (level > 0) _quiet++;
                foreach (var action in Sequence(entries, ref at, depth + 1)) branch.ElseActions.Add(action);
                if (level > 0) _quiet--;
                branch.ElseBranch = true;
                end = at;
            }

            if (parent is null) outer = branch;
            else parent.BranchActions.Add(branch);
            parent = branch;
        }
        i = end;
        actions.Add(outer!);
    }

    private void ReadFlags(bool clears, string text, int line, List<PageAction> actions)
    {
        var names = Backticked().Matches(text).Select(x => x.Groups[1].Value.Trim()).Where(x => x.Length > 0).ToList();
        if (names.Count == 0) Warn(line, "Put each flag in backticks, like **Sets:** `rusk_knows_baby`.");

        foreach (var name in names)
        {
            if (name.Split('=') is [var variable, var value] && !clears)
            {
                actions.Add(new FlowAction { ConditionType = FlowConditionType.Variable, VariableName = variable.Trim(), VariableValue = value.Trim() });
            }
            else actions.Add(new FlowAction { ConditionType = FlowConditionType.Switch, SwitchName = name, SwitchValue = !clears });
        }
    }

    private void ReadPlay(bool firstOf, string text, int line, List<PageAction> actions)
    {
        var keys = Backticked().Matches(text).Select(x => x.Groups[1].Value.Trim()).Where(x => x.Length > 0).ToList();
        if (keys.Count == 0)
        {
            Warn(line, "Put the talk's key in backticks, like **Play:** `rusk_idle`.");
            return;
        }
        foreach (var key in keys) _mentionedKeys.Add((key, line, _key));

        var play = new PlayConversationAction { FirstMatching = firstOf || keys.Count > 1 };
        if (play.FirstMatching) play.Keys.AddRange(keys);
        else play.Key = keys[0];
        actions.Add(play);
    }

    // **One of:** picks one of the options under it at random, each "when" a condition passes or always
    private void ReadOneOf(Entry entry, List<Entry> entries, ref int i, int depth, List<PageAction> actions)
    {
        var random = new RandomLineAction();
        while (i < entries.Count && entries[i].Depth == depth + 1)
        {
            var option = entries[i];
            i++;

            var text = option.Text.Trim().TrimStart('▸').Trim();
            var line = new RandomLine();
            if (When().Match(text) is { Success: true } when)
            {
                List<string> problems = [];
                var clauses = Clauses(ScriptClauses.ParseAll(when.Groups[1].Value, context, problems), option.Line);
                foreach (var problem in problems) Warn(option.Line, problem);
                if (clauses.Count > 1) Warn(option.Line, "A random line has one condition, so only the first is kept.");
                if (clauses.Count > 0) line.Condition = Condition(clauses[0]);
            }
            foreach (var action in Sequence(entries, ref i, depth + 2)) line.Actions.Add(action);
            random.Lines.Add(line);
        }
        if (random.Lines.Count == 0) Warn(entry.Line, "**One of:** has no options under it.");
        actions.Add(random);
    }

    private void Flush(Block block, IList<PageAction> actions)
    {
        // a beat at either end of a block is only the gap between sections
        while (block.Paragraphs.Count > 0 && IsBeat(block.Paragraphs[0])) block.Paragraphs.RemoveAt(0);
        while (block.Paragraphs.Count > 0 && IsBeat(block.Paragraphs[^1])) block.Paragraphs.RemoveAt(block.Paragraphs.Count - 1);
        if (block.Paragraphs.Count == 0) return;

        List<string> lines = [];
        List<int> sources = [];
        foreach (var paragraph in block.Paragraphs)
        {
            if (lines.Count > 0)
            {
                lines.Add(string.Empty);
                sources.Add(sources[^1]);
            }
            foreach (var source in paragraph)
            {
                lines.Add(source.Text);
                sources.Add(source.Line);
            }
        }
        block.Paragraphs.Clear();

        var dialogue = new DialogueAction { Script = string.Join("\n", lines), Style = _style };
        _sources[dialogue] = sources;
        actions.Add(dialogue);
    }

    private List<PageAction> Changes(string code, int line)
    {
        List<PageAction> changes = [];
        foreach (var part in code.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0))
        {
            if (Change().Match(part) is not { Success: true } change)
            {
                Warn(line, $"\"{part}\" isn't an influence change, like `Rusk +3`.");
                continue;
            }

            var name = change.Groups[1].Value.Trim();
            var amount = int.Parse(change.Groups[3].Value) * (change.Groups[2].Value == "-" ? -1 : 1);
            var actor = context.Actor(name);
            if (actor is null) Warn(line, $"There's no actor called \"{name}\" for `{part}`.");
            else if (!context.HasInfluence(actor.Guid)) Warn(line, $"{actor.Name} has no influence set up on the Relationships page.");

            changes.Add(new ChangeInfluenceAction { ActorId = actor?.Guid, ActorName = actor?.Name ?? name, Amount = amount });
        }
        return changes;
    }

    #endregion

    #region Payoffs and Idle Lines

    // each group of "### If ..." blocks after a note becomes scene talks, played with one Play Conversation set to the
    // first that matches; their keys are made up from the file's owner
    private void BuildPayoffs(List<Draft> groups)
    {
        var used = groups.Where(x => x.Items.Count > 0).ToList();
        for (var group = 0; group < used.Count; group++)
        {
            var title = FirstSentence(used[group].Title) is { Length: > 0 } note ? note : "Scene payoff";
            List<string> keys = [];
            for (var item = 0; item < used[group].Items.Count; item++)
            {
                var draft = used[group].Items[item];
                var key = used.Count == 1 ? $"{_prefix}_payoff_{item + 1}" : $"{_prefix}_payoff_{group + 1}_{item + 1}";
                if (_result.Talks.Any(x => x.Key.Equals(key, StringComparison.OrdinalIgnoreCase))) key = $"{key}_scene";
                _key = key;
                _choices = 0;
                _style = DialogueStyle.Window;

                var talk = NewTalk(key, $"{title}: {draft.Title}", ConversationKind.Scene, null);
                if (IfHeading().Match(draft.Title) is { Success: true } condition)
                {
                    List<string> problems = [];
                    foreach (var clause in Clauses(ScriptClauses.ParseAll(condition.Groups[1].Value, context, problems), draft.Line)) talk.Conditions.Add(Condition(clause));
                    foreach (var problem in problems) Warn(draft.Line, problem);
                }
                else if (!draft.Title.StartsWith("Otherwise", StringComparison.OrdinalIgnoreCase) && !draft.Title.StartsWith("Always", StringComparison.OrdinalIgnoreCase))
                {
                    Warn(draft.Line, $"\"{draft.Title}\" should start with If, or be Otherwise (or Always).");
                }

                var at = 0;
                foreach (var action in Sequence(Tokenize(draft.Body), ref at, 1)) talk.Actions.Add(action);
                Add(talk);
                keys.Add(key);
            }
            _key = null;
            _result.Notes.Add(new ScriptNote(used[group].Line, null,
                $"{title}: play {string.Join(", ", keys)} with one Play Conversation set to the first that matches.", false));
        }
    }

    // "### Brothers / Blood Brothers" groups are the owner's idle lines at those tiers, one picked at random. A group
    // that isn't tiers but says when in brackets ("### Burned (flag rusk_burned, ...)") is an idle talk of its own,
    // played in full and ahead of the random lines
    private void BuildIdle(List<Draft> groups)
    {
        if (groups.Count == 0) return;
        if (_owner is not { } owner)
        {
            Warn(groups[0].Line, "Idle lines need the file's title to name an actor, so they were left out.");
            return;
        }

        var key = $"{_prefix}_idle";
        var random = new RandomLineAction();
        foreach (var group in groups)
        {
            var bracket = HeadingNote().Match(group.Title);
            var name = bracket.Success ? bracket.Groups[1].Value.Trim() : group.Title;
            var tiers = name.Split('/').Select(x => context.TierIndex(owner.Guid, x.Trim())).ToList();
            var entries = Tokenize(group.Body);

            if (tiers.All(x => x is not null))
            {
                _key = key;
                _style = DialogueStyle.Window;
                var condition = TierGroup(owner, [.. tiers.Select(x => x!.Value)], group.Line);
                foreach (var item in Items(entries))
                {
                    var line = new RandomLine { Condition = condition() };
                    var at = 0;
                    foreach (var action in Sequence(item, ref at, 1)) line.Actions.Add(action);
                    random.Lines.Add(line);
                }
                continue;
            }

            if (bracket.Success)
            {
                var special = $"{key}_{Slug(name)}";
                _key = special;
                _choices = 0;
                _style = DialogueStyle.Window;

                var talk = NewTalk(special, $"{owner.Name}: {name}", ConversationKind.Idle, owner);
                talk.Priority = 1;
                List<string> problems = [];
                foreach (var clause in Clauses(ScriptClauses.Parse(bracket.Groups[2].Value.Split(',')[0], context, problems), group.Line)) talk.Conditions.Add(Condition(clause));
                foreach (var problem in problems) Warn(group.Line, problem);

                var at = 0;
                foreach (var action in Sequence(entries, ref at, 1)) talk.Actions.Add(action);
                Add(talk);
                continue;
            }

            _key = key;
            Warn(group.Line, $"\"{name}\" isn't one of {owner.Name}'s tiers, so its lines can play at any tier.");
            foreach (var item in Items(entries))
            {
                var line = new RandomLine();
                var at = 0;
                foreach (var action in Sequence(item, ref at, 1)) line.Actions.Add(action);
                random.Lines.Add(line);
            }
        }

        if (random.Lines.Count == 0) return;

        var idle = NewTalk(key, $"{owner.Name}: idle lines", ConversationKind.Idle, owner);
        idle.Actions.Add(random);
        Add(idle);
    }

    // the list's items, each with the lines nested under it
    private static IEnumerable<List<Entry>> Items(List<Entry> entries)
    {
        List<Entry>? item = null;
        foreach (var entry in entries)
        {
            if (entry.Depth <= 1 || item is null)
            {
                if (item is not null) yield return item;
                item = [];
            }
            item.Add(entry);
        }
        if (item is not null) yield return item;
    }

    // the condition for a group of tiers: one tier exactly, or a run reaching the top or the bottom
    private Func<Condition> TierGroup(Fighter owner, List<int> tiers, int line)
    {
        var sorted = tiers.Distinct().Order().ToList();
        var top = context.TierCount(owner.Guid);
        var joined = sorted[^1] - sorted[0] == sorted.Count - 1;

        Comparison comparison;
        int tier;
        if (sorted.Count == 1) (comparison, tier) = (Comparison.Equals, sorted[0]);
        else if (joined && sorted[^1] == top) (comparison, tier) = (Comparison.GreaterThanOrEquals, sorted[0]);
        else if (joined && sorted[0] == 1) (comparison, tier) = (Comparison.LessThanOrEquals, sorted[^1]);
        else
        {
            Warn(line, "Idle tiers have to be one tier, or a run of them from the top or the bottom.");
            (comparison, tier) = (Comparison.GreaterThanOrEquals, sorted[0]);
        }

        return () => new TierCondition { ActorId = owner.Guid, ActorName = owner.Name, Comparison = comparison, Tier = tier, TierName = context.TierName(owner.Guid, tier) };
    }

    #endregion

    #region Checks

    private void Add(Conversation talk)
    {
        Check(talk.Actions);
        Check(talk.RefuseActions);
        _result.Talks.Add(talk);
    }

    // every block is read the way the editor reads it, so unknown faces and speakers show here, at the script's line
    private void Check(IEnumerable<PageAction> actions)
    {
        foreach (var action in actions)
        {
            switch (action)
            {
                case DialogueAction dialogue:
                    var script = DialogueParser.Parse(dialogue.Script, context.Values);
                    var sources = _sources.GetValueOrDefault(dialogue) ?? [];
                    foreach (var warning in script.Warnings)
                    {
                        var line = warning.Line >= 1 && warning.Line <= sources.Count ? sources[warning.Line - 1] : sources.FirstOrDefault();
                        Warn(line, warning.Message);
                    }
                    break;
                case BranchAction branch:
                    Check(branch.BranchActions);
                    Check(branch.ElseActions);
                    break;
                case SwitchAction cases:
                    foreach (var item in cases.Cases) Check(item.Actions);
                    Check(cases.OtherwiseActions);
                    break;
                case RandomLineAction random:
                    foreach (var line in random.Lines) Check(line.Actions);
                    break;
            }
        }
    }

    // a talk mentioned by key (seen, Play) has to be in the game or in this file
    private void CheckKeys()
    {
        var known = context.Conversations.Select(x => x.Key).Concat(_result.Talks.Select(x => x.Key)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, line, talk) in _mentionedKeys.Where(x => !known.Contains(x.Key)))
        {
            _result.Notes.Add(new ScriptNote(line, talk, $"No talk has the key `{key}`."));
        }
    }

    #endregion

    #region Helpers

    private Conversation NewTalk(string key, string title, ConversationKind kind, Fighter? owner)
    {
        var talk = new Conversation { Key = key, Name = key, Title = title, Kind = kind, Owner = owner?.Guid };
        if (owner is not null) talk.Participants.Add(owner.Guid);
        return talk;
    }

    // keeps a note of the talks a clause mentions, to check they exist once the whole file is read
    private List<ScriptClause> Clauses(List<ScriptClause> clauses, int line)
    {
        foreach (var clause in clauses.Where(x => x.Kind == ClauseKind.Seen)) _mentionedKeys.Add((clause.Name, line, _key));
        return clauses;
    }

    private Condition Condition(ScriptClause clause)
    {
        var condition = ScriptClauses.ToCondition(clause);
        if (condition is TierCondition tier) tier.TierName = context.TierName(clause.Actor, clause.Number);
        return condition;
    }

    private void Warn(int line, string message)
    {
        if (_quiet == 0) _result.Notes.Add(new ScriptNote(line, _key, message));
    }

    private static (string Line, string? Influence) SplitInfluence(string text) =>
        TrailingInfluence().Match(text) is { Success: true } match ? (match.Groups[1].Value.TrimEnd(), match.Groups[2].Value) : (text, null);

    private static string Label(string option) => Emphasis().Replace(option, string.Empty).Trim().Trim('"', '“', '”').Trim();

    private static bool IsBeat(List<Source> paragraph) => paragraph is [{ Text: var text }] && text.Trim() == "---";

    private static bool IsYes(string value) => value.Trim().ToLowerInvariant() is "yes" or "true" or "on";

    private static string FirstSentence(string text)
    {
        var plain = Emphasis().Replace(text, string.Empty).Trim();
        var stop = plain.IndexOf(". ", StringComparison.Ordinal);
        return (stop > 0 ? plain[..stop] : plain).TrimEnd('.');
    }

    private static string Slug(string text) => NotKey().Replace(text.Trim().ToLowerInvariant(), "_").Trim('_');

    [GeneratedRegex(@"^(#{1,6})\s+(.*)$")]
    private static partial Regex Heading();

    [GeneratedRegex(@"^`([^`]+)`$")]
    private static partial Regex KeyLine();

    [GeneratedRegex(@"^\*\*\s*([A-Za-z ]+?)\s*:?\s*\*\*\s*:?\s*(.*)$")]
    private static partial Regex Setting();

    [GeneratedRegex(@"^(\s*)-\s+(.*)$")]
    private static partial Regex ListItem();

    [GeneratedRegex(@"^\*\*Choose:?\*\*:?(.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex Choose();

    [GeneratedRegex(@"^\s*`([^`]+)`(.*)$")]
    private static partial Regex VariableFirst();

    [GeneratedRegex(@"^\*\*If\*\*\s+(.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex If();

    [GeneratedRegex(@"^\*\*Otherwise:?\*\*:?\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex Otherwise();

    [GeneratedRegex(@"^\*\*(Sets|Clears):?\*\*:?(.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex Flags();

    [GeneratedRegex(@"^\*\*Play( first of)?:?\*\*:?(.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex Play();

    [GeneratedRegex(@"^\*\*One of:?\*\*:?\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex OneOf();

    [GeneratedRegex(@"^when\s+(.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex When();

    [GeneratedRegex(@"^·?\s*`([^`]*[+-]\s*\d+[^`]*)`$")]
    private static partial Regex InfluenceOnly();

    [GeneratedRegex(@"^(.*?)\s*·\s*`([^`]*[+-]\s*\d+[^`]*)`\s*$")]
    private static partial Regex TrailingInfluence();

    [GeneratedRegex(@"^(.+?)\s*([+-])\s*(\d+)$")]
    private static partial Regex Change();

    [GeneratedRegex("`([^`]+)`")]
    private static partial Regex Backticked();

    [GeneratedRegex(@"^If\s+(.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex IfHeading();

    [GeneratedRegex(@"^(.*?)\s*\((.*)\)\s*$")]
    private static partial Regex HeadingNote();

    [GeneratedRegex(@"^Scene( Payoffs)?:?\s*", RegexOptions.IgnoreCase)]
    private static partial Regex SceneName();

    [GeneratedRegex(@"\b[A-Z][\w'-]*(?:\s+[A-Z][\w'-]*)*")]
    private static partial Regex StageNames();

    [GeneratedRegex(@"[*_]+")]
    private static partial Regex Emphasis();

    [GeneratedRegex(@"[^a-z0-9]+")]
    private static partial Regex NotKey();

    #endregion
}
