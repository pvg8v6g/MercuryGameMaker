using System.Text.RegularExpressions;
using GameLibrary.Enumerations;
using GameLibrary.Models.Actions;
using GameLibrary.Models.Conditions;

namespace GameLibrary.Dialogue.Scripts;

public enum ClauseKind
{
    Switch,
    Variable,
    Seen,
    Influence,
    Tier,
    Location,
    InParty
}

/// <summary>
/// One condition written in a talk script's words (DialogueSystem.md section 7, Script import): "chapter 5", "flag
/// rusk_burned", "seen rusk_05_pits", "Rusk ≥ 40", "Rusk tier ≥ Brothers", "place camp", "in party Aeron". Positive is
/// false for the "not" forms. The same clause can become a talk's condition or an If (Branch) action, and both turn
/// back into the same words when a talk is exported.
/// </summary>
public sealed record ScriptClause(ClauseKind Kind, string Name, bool Positive = true, Comparison Comparison = Comparison.Equals, string Value = "", Guid? Actor = null)
{
    public int Number => int.TryParse(Value, out var number) ? number : 0;
}

/// <summary>
/// Reads and writes the clauses of a talk script's When, Until and Needs lines and its **If** blocks.
/// </summary>
public static partial class ScriptClauses
{
    #region Reading

    // a When, Until or Needs line: clauses split by commas, with notes in brackets left out. A name on its own after
    // "in party" carries on the party ("in party Elise, Sabine")
    public static List<ScriptClause> ParseList(string text, ScriptContext context, List<string> problems)
    {
        List<ScriptClause> clauses = [];
        var inParty = false;
        foreach (var piece in BracketNote().Replace(text, string.Empty).Split(','))
        {
            var part = piece.Trim();
            if (part.Length == 0) continue;
            if (OrWord().IsMatch(part))
            {
                problems.Add($"\"{part}\" uses \"or\", but all of a talk's conditions have to pass: split it into two talks, or have the story set one flag for either.");
                continue;
            }

            if (inParty && context.Actor(part) is { } actor)
            {
                clauses.Add(new ScriptClause(ClauseKind.InParty, actor.Name, Actor: actor.Guid));
                continue;
            }

            var parsed = Parse(part, context, problems);
            clauses.AddRange(parsed);
            inParty = parsed.Count > 0 && parsed[^1].Kind == ClauseKind.InParty;
        }
        return clauses;
    }

    // an **If**'s condition: clauses joined by "and"
    public static List<ScriptClause> ParseAll(string text, ScriptContext context, List<string> problems)
    {
        if (OrWord().IsMatch(text)) problems.Add($"\"{text}\" uses \"or\", which a script can't say: write two **If** blocks instead.");

        List<ScriptClause> clauses = [];
        foreach (var part in AndWord().Split(BracketNote().Replace(text, string.Empty)))
        {
            if (part.Trim().Length > 0) clauses.AddRange(Parse(part.Trim(), context, problems));
        }
        return clauses;
    }

    // one clause, which can be two (a chapter range); nothing, with a problem, when it can't be read
    public static List<ScriptClause> Parse(string text, ScriptContext context, List<string> problems)
    {
        var chapter = context.ChapterVariable;
        var clause = text.Trim().TrimEnd('.');

        if (ChapterRange().Match(clause) is { Success: true } range)
        {
            return
            [
                new ScriptClause(ClauseKind.Variable, chapter, Comparison: Comparison.GreaterThanOrEquals, Value: range.Groups[1].Value),
                new ScriptClause(ClauseKind.Variable, chapter, Comparison: Comparison.LessThanOrEquals, Value: range.Groups[2].Value)
            ];
        }
        if (ChapterFrom().Match(clause) is { Success: true } from)
        {
            return [new ScriptClause(ClauseKind.Variable, chapter, Comparison: Comparison.GreaterThanOrEquals, Value: from.Groups[1].Value)];
        }
        if (ChapterSide().Match(clause) is { Success: true } side)
        {
            var before = side.Groups[1].Value.Equals("before", StringComparison.OrdinalIgnoreCase);
            return [new ScriptClause(ClauseKind.Variable, chapter, Comparison: before ? Comparison.LessThan : Comparison.GreaterThan, Value: side.Groups[2].Value)];
        }
        if (InParty().Match(clause) is { Success: true } party)
        {
            List<ScriptClause> people = [];
            foreach (var name in AndWord().Split(party.Groups[2].Value).Select(x => x.Trim()).Where(x => x.Length > 0))
            {
                if (context.Actor(name) is { } actor) people.Add(new ScriptClause(ClauseKind.InParty, actor.Name, party.Groups[1].Length == 0, Actor: actor.Guid));
                else problems.Add($"There's no actor called \"{name}\".");
            }
            return people;
        }
        if (Keyed().Match(clause) is { Success: true } keyed)
        {
            var positive = keyed.Groups[1].Length == 0;
            var name = keyed.Groups[3].Value;
            return keyed.Groups[2].Value.ToLowerInvariant() switch
            {
                "flag" => [new ScriptClause(ClauseKind.Switch, name, positive)],
                "seen" => [new ScriptClause(ClauseKind.Seen, name, positive)],
                _ => [new ScriptClause(ClauseKind.Location, name, positive)]
            };
        }
        if (Story().Match(clause) is { Success: true } story)
        {
            // "after smugglers_caves" is a story flag that's on; "before fold_entered" is one that's still off
            return [new ScriptClause(ClauseKind.Switch, story.Groups[2].Value, story.Groups[1].Value.Equals("after", StringComparison.OrdinalIgnoreCase))];
        }
        if (Compared().Match(clause) is { Success: true } compared)
        {
            var left = compared.Groups[1].Value.Trim();
            var comparison = ComparisonOf(compared.Groups[3].Value);
            var right = compared.Groups[4].Value.Trim();

            if (compared.Groups[2].Success)
            {
                if (context.Actor(left) is not { } who)
                {
                    problems.Add($"There's no actor called \"{left}\".");
                    return [];
                }
                if (context.TierIndex(who.Guid, right) is not { } tier)
                {
                    problems.Add($"{who.Name} has no tier called \"{right}\".");
                    return [];
                }
                return [new ScriptClause(ClauseKind.Tier, who.Name, Comparison: comparison, Value: tier.ToString(), Actor: who.Guid)];
            }
            if (context.Actor(left) is { } actor)
            {
                if (!int.TryParse(right, out _))
                {
                    problems.Add($"\"{clause}\" needs a number for {actor.Name}'s influence.");
                    return [];
                }
                if (!context.HasInfluence(actor.Guid)) problems.Add($"{actor.Name} has no influence set up on the Relationships page.");
                return [new ScriptClause(ClauseKind.Influence, actor.Name, Comparison: comparison, Value: right, Actor: actor.Guid)];
            }
            return [new ScriptClause(ClauseKind.Variable, left, Comparison: comparison, Value: right)];
        }
        if (Bare().IsMatch(clause)) return [new ScriptClause(ClauseKind.Switch, clause)];

        problems.Add($"\"{clause}\" isn't a condition a script can say.");
        return [];
    }

    #endregion

    #region Conditions and Ifs

    // a clause as a talk's condition. A When line's people and places go to the talk's Participants and Where instead,
    // so these are for Until, Needs and anywhere else a condition list is wanted
    public static Condition ToCondition(ScriptClause clause) => clause.Kind switch
    {
        ClauseKind.Switch => new SwitchCondition { SwitchName = clause.Name, Value = clause.Positive },
        ClauseKind.Variable => new VariableCondition { VariableName = clause.Name, Comparison = clause.Comparison, Value = clause.Value },
        ClauseKind.Seen => new SeenCondition { Key = clause.Name, Seen = clause.Positive },
        ClauseKind.Influence => new InfluenceCondition { ActorId = clause.Actor, ActorName = clause.Name, Comparison = clause.Comparison, Value = clause.Number },
        ClauseKind.Tier => new TierCondition { ActorId = clause.Actor, ActorName = clause.Name, Comparison = clause.Comparison, Tier = clause.Number },
        ClauseKind.Location => new LocationCondition { Tag = clause.Name, Is = clause.Positive },
        _ => clause.Positive ? new ActorCondition { OwnActor = clause.Actor } : new ActorCondition { DoNotOwnActor = clause.Actor }
    };

    public static ScriptClause? FromCondition(Condition condition, ScriptContext context) => condition switch
    {
        SwitchCondition x when x.SwitchName is { Length: > 0 } => new ScriptClause(ClauseKind.Switch, x.SwitchName, x.Value),
        VariableCondition x when x.VariableName is { Length: > 0 } => new ScriptClause(ClauseKind.Variable, x.VariableName, Comparison: x.Comparison, Value: x.Value ?? string.Empty),
        SeenCondition x when x.Key is { Length: > 0 } => new ScriptClause(ClauseKind.Seen, x.Key, x.Seen),
        InfluenceCondition x => new ScriptClause(ClauseKind.Influence, context.ActorName(x.ActorId, x.ActorName), Comparison: x.Comparison, Value: x.Value.ToString(), Actor: x.ActorId),
        TierCondition x => new ScriptClause(ClauseKind.Tier, context.ActorName(x.ActorId, x.ActorName), Comparison: x.Comparison, Value: x.Tier.ToString(), Actor: x.ActorId),
        LocationCondition x when x.Tag is { Length: > 0 } => new ScriptClause(ClauseKind.Location, x.Tag, x.Is),
        ActorCondition { OwnActor: { } own } => new ScriptClause(ClauseKind.InParty, context.ActorName(own, null), Actor: own),
        ActorCondition { DoNotOwnActor: { } not } => new ScriptClause(ClauseKind.InParty, context.ActorName(not, null), false, Actor: not),
        _ => null
    };

    public static BranchAction ToBranch(ScriptClause clause)
    {
        var branch = new BranchAction();
        switch (clause.Kind)
        {
            case ClauseKind.Switch:
                branch.ConditionType = BranchConditionType.Switch;
                branch.SwitchConditionName = clause.Name;
                branch.SwitchConditionValue = clause.Positive;
                break;
            case ClauseKind.Variable:
                branch.ConditionType = BranchConditionType.Variable;
                branch.VariableConditionName = clause.Name;
                branch.VariableConditionComparison = clause.Comparison;
                branch.VariableConditionValue = clause.Value;
                break;
            case ClauseKind.Seen:
                branch.ConditionType = BranchConditionType.ConversationSeen;
                branch.SeenConditionKey = clause.Name;
                branch.SeenConditionValue = clause.Positive;
                break;
            case ClauseKind.Influence:
            case ClauseKind.Tier:
                branch.ConditionType = clause.Kind == ClauseKind.Tier ? BranchConditionType.InfluenceTier : BranchConditionType.Influence;
                branch.InfluenceConditionActor = clause.Actor;
                branch.InfluenceConditionComparison = clause.Comparison;
                branch.InfluenceConditionValue = clause.Number;
                break;
            case ClauseKind.Location:
                branch.ConditionType = BranchConditionType.Location;
                branch.LocationConditionTag = clause.Name;
                branch.LocationConditionValue = clause.Positive;
                break;
            case ClauseKind.InParty:
                branch.ConditionType = BranchConditionType.ActorInParty;
                branch.ActorInPartyConditionActor = clause.Actor;
                branch.ActorInPartyConditionValue = clause.Positive;
                break;
        }
        return branch;
    }

    public static ScriptClause? FromBranch(BranchAction branch, ScriptContext context) => branch.ConditionType switch
    {
        BranchConditionType.Switch when branch.SwitchConditionName is { Length: > 0 } name => new ScriptClause(ClauseKind.Switch, name, branch.SwitchConditionValue),
        BranchConditionType.Variable when branch.VariableConditionName is { Length: > 0 } name =>
            new ScriptClause(ClauseKind.Variable, name, Comparison: branch.VariableConditionComparison ?? Comparison.Equals, Value: branch.VariableConditionValue ?? string.Empty),
        BranchConditionType.ConversationSeen when branch.SeenConditionKey is { Length: > 0 } key => new ScriptClause(ClauseKind.Seen, key, branch.SeenConditionValue),
        BranchConditionType.Influence or BranchConditionType.InfluenceTier when branch.InfluenceConditionActor is { } actor => new ScriptClause(
            branch.ConditionType == BranchConditionType.InfluenceTier ? ClauseKind.Tier : ClauseKind.Influence, context.ActorName(actor, null),
            Comparison: branch.InfluenceConditionComparison ?? Comparison.Equals, Value: (branch.InfluenceConditionValue ?? 0).ToString(), Actor: actor),
        BranchConditionType.Location when branch.LocationConditionTag is { Length: > 0 } tag => new ScriptClause(ClauseKind.Location, tag, branch.LocationConditionValue),
        BranchConditionType.ActorInParty when branch.ActorInPartyConditionActor is { } actor =>
            new ScriptClause(ClauseKind.InParty, context.ActorName(actor, null), branch.ActorInPartyConditionValue, Actor: actor),
        _ => null
    };

    #endregion

    #region Writing

    // the clause in a script's words, the way Parse reads it back
    public static string Write(ScriptClause clause, ScriptContext context)
    {
        var not = clause.Positive ? string.Empty : "not ";
        return clause.Kind switch
        {
            ClauseKind.Switch => $"{not}flag {clause.Name}",
            ClauseKind.Seen => $"{not}seen {clause.Name}",
            ClauseKind.Location => $"{not}place {clause.Name}",
            ClauseKind.InParty => $"{not}in party {clause.Name}",
            ClauseKind.Influence => $"{clause.Name} {Symbol(clause.Comparison)} {clause.Value}",
            ClauseKind.Tier => $"{clause.Name} tier {Symbol(clause.Comparison)} {context.TierName(clause.Actor, clause.Number)}",
            ClauseKind.Variable when clause.Name.Equals(context.ChapterVariable, StringComparison.OrdinalIgnoreCase) => clause.Comparison switch
            {
                Comparison.GreaterThanOrEquals => $"chapter {clause.Value}",
                Comparison.LessThan => $"before chapter {clause.Value}",
                Comparison.GreaterThan => $"after chapter {clause.Value}",
                _ => $"chapter {Symbol(clause.Comparison)} {clause.Value}"
            },
            _ => $"{clause.Name} {Symbol(clause.Comparison)} {clause.Value}"
        };
    }

    // a list of clauses, with "chapter 5" and "chapter ≤ 12" written together as "chapter 5-12"
    public static List<string> WriteList(IReadOnlyList<ScriptClause> clauses, ScriptContext context)
    {
        List<string> parts = [];
        var used = new HashSet<int>();
        for (var i = 0; i < clauses.Count; i++)
        {
            if (used.Contains(i)) continue;
            var clause = clauses[i];
            if (IsChapter(clause, context, Comparison.GreaterThanOrEquals))
            {
                var end = clauses.Select((x, index) => (x, index)).FirstOrDefault(x => !used.Contains(x.index) && x.index != i && IsChapter(x.x, context, Comparison.LessThanOrEquals));
                if (end.x is not null)
                {
                    used.Add(end.index);
                    parts.Add($"chapter {clause.Value}-{end.x.Value}");
                    continue;
                }
            }
            parts.Add(Write(clause, context));
        }
        return parts;
    }

    public static string Symbol(Comparison comparison) => comparison switch
    {
        Comparison.GreaterThanOrEquals => "≥",
        Comparison.LessThanOrEquals => "≤",
        Comparison.GreaterThan => ">",
        Comparison.LessThan => "<",
        Comparison.NotEquals => "≠",
        _ => "="
    };

    #endregion

    #region Private

    private static bool IsChapter(ScriptClause clause, ScriptContext context, Comparison comparison) =>
        clause.Kind == ClauseKind.Variable && clause.Comparison == comparison && clause.Name.Equals(context.ChapterVariable, StringComparison.OrdinalIgnoreCase);

    private static Comparison ComparisonOf(string symbol) => symbol switch
    {
        "≥" or ">=" => Comparison.GreaterThanOrEquals,
        "≤" or "<=" => Comparison.LessThanOrEquals,
        ">" => Comparison.GreaterThan,
        "<" => Comparison.LessThan,
        "≠" or "!=" => Comparison.NotEquals,
        _ => Comparison.Equals
    };

    [GeneratedRegex(@"\([^)]*\)")]
    private static partial Regex BracketNote();

    [GeneratedRegex(@"\s+and\s+", RegexOptions.IgnoreCase)]
    private static partial Regex AndWord();

    [GeneratedRegex(@"\s+or\s+", RegexOptions.IgnoreCase)]
    private static partial Regex OrWord();

    [GeneratedRegex(@"^chapters?\s+(\d+)\s*(?:-|–|to)\s*(\d+)$", RegexOptions.IgnoreCase)]
    private static partial Regex ChapterRange();

    [GeneratedRegex(@"^chapter\s+(\d+)$", RegexOptions.IgnoreCase)]
    private static partial Regex ChapterFrom();

    [GeneratedRegex(@"^(before|after)\s+chapter\s+(\d+)$", RegexOptions.IgnoreCase)]
    private static partial Regex ChapterSide();

    [GeneratedRegex(@"^(not\s+)?in\s+(?:the\s+)?party\s+(.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex InParty();

    [GeneratedRegex(@"^(not\s+)?(flag|seen|place|at)\s+([\w.-]+)$", RegexOptions.IgnoreCase)]
    private static partial Regex Keyed();

    [GeneratedRegex(@"^(before|after)\s+([\w.-]+)$", RegexOptions.IgnoreCase)]
    private static partial Regex Story();

    [GeneratedRegex(@"^(.+?)\s*(\btier\b)?\s*(≥|≤|≠|>=|<=|!=|==|=|>|<)\s*(.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex Compared();

    [GeneratedRegex(@"^[\w.-]+$")]
    private static partial Regex Bare();

    #endregion
}
