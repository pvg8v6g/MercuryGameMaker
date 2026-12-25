using System.Globalization;
using GameLibrary.Models;

namespace GameLibrary.Dialogue;

/// <summary>
/// The rules around value tags that every IDialogueValues shares: nested names, fallbacks, a switch's on / off words,
/// number separators, option conditions, Switch matching, and the editor's check for broken references.
/// </summary>
public static class DialogueValues
{
    // a nested name ({item:{var:picked}}) is answered first; {leader} is {party:1}. Null when the reference is broken
    public static DialogueValue? Resolve(DialogueTag tag, IDialogueValues values)
    {
        var name = tag.Name;
        if (tag.NameTag is { } inner)
        {
            name = Resolve(inner, values)?.Text;
            if (string.IsNullOrEmpty(name)) return null;
        }

        return tag.Kind == DialogueTag.Leader
            ? values.Value(DialogueTag.Party, "1", tag.Property)
            : values.Value(tag.Kind, name, tag.Property);
    }

    /// <summary>What the player sees for a tag, and the icon shown before it. A broken reference prints nothing.</summary>
    public static string Print(DialogueTag tag, IDialogueValues values, out GameIcon? icon)
    {
        icon = null;
        var value = Resolve(tag, values);

        if (tag.Kind == DialogueTag.Switch)
        {
            if (value is null) return string.Empty;
            var on = IsOn(value.Text);
            if (tag.Options.Count == 0) return on ? "on" : "off";
            return on ? tag.Options[0] : tag.Options.Count > 1 ? tag.Options[1] : string.Empty;
        }

        // the fallback covers a missing or empty value ({var:nickname|stranger})
        if (value is null || value.Text.Length == 0) return tag.Options.Count > 0 ? tag.Options[0] : string.Empty;

        icon = value.Icon is { IsNone: false } ? value.Icon : null;
        return IsNumeric(tag) && long.TryParse(value.Text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)
            ? number.ToString("#,0", CultureInfo.InvariantCulture)
            : value.Text;
    }

    /// <summary>
    /// What the player sees for a tag as pieces, each with the icon shown before it: one piece, or a list's parts
    /// ({received}). A broken reference prints nothing.
    /// </summary>
    public static IReadOnlyList<(string Text, GameIcon? Icon)> PrintParts(DialogueTag tag, IDialogueValues values)
    {
        if (tag.Kind == DialogueTag.Received && tag.Property is null && Resolve(tag, values) is { Parts: { } parts })
        {
            return [.. parts.Select(x => (x.Text, x.Icon is { IsNone: false } ? x.Icon : null))];
        }

        var text = Print(tag, values, out var icon);
        return [(text, icon)];
    }

    /// <summary>Whether an option's condition passes.</summary>
    public static bool Test(DialogueCondition condition, IDialogueValues values)
    {
        var value = Resolve(condition.Tag, values)?.Text ?? string.Empty;
        var result = condition.Operator is null ? IsOn(value) : Compare(value, condition.Operator, condition.Value ?? string.Empty);
        return condition.Negate ? !result : result;
    }

    /// <summary>
    /// Whether a Switch case value matches the variable: as numbers when both are numbers (5 matches 05), otherwise as
    /// text ignoring capitals (odette matches Odette).
    /// </summary>
    public static bool Same(string? value, string? caseValue)
    {
        value = value?.Trim() ?? string.Empty;
        caseValue = caseValue?.Trim() ?? string.Empty;
        return TryNumber(value, out var a) && TryNumber(caseValue, out var b) ? a == b : string.Equals(value, caseValue, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Adds a warning for every reference in the script that doesn't exist: unknown actors, faces, items, attributes
    /// and the like. Variables and switches are never broken, an unset one is just empty or off.
    /// </summary>
    public static void Check(DialogueScript script, IDialogueValues values)
    {
        foreach (var box in script.Boxes)
        {
            if (box.Speaker is { } speaker) CheckSpeaker(script, box.Line, speaker, values);
            CheckRuns(script, box.Runs, values);
            CheckFaces(script, box, values);
        }

        if (script.Question is { } question)
        {
            if (question.Chooser is { } chooser)
            {
                CheckSpeaker(script, question.Line, chooser, values);
                if (chooser.Tag is null && values.Actor(chooser.Name) is null && chooser.Expression is null && chooser.ExpressionNumber is null)
                {
                    script.Warnings.Add(new DialogueWarning(question.Line, $"\"{chooser.Name}\" isn't an actor, so no face shows while the player answers."));
                }
            }

            CheckRuns(script, question.StartsWith, values);
            foreach (var option in question.Options)
            {
                CheckRuns(script, option.Runs, values);
                if (option.Condition is { } condition) CheckTag(script, condition.Tag, values);
            }
        }

        script.Warnings.Sort((a, b) => a.Line.CompareTo(b.Line));
    }

    #region Private

    private static void CheckRuns(DialogueScript script, IEnumerable<DialogueRun> runs, IDialogueValues values)
    {
        foreach (var run in runs)
        {
            if (run.Tag is { } tag) CheckTag(script, tag, values);
        }
    }

    private static void CheckTag(DialogueScript script, DialogueTag tag, IDialogueValues values)
    {
        // a nested name is only known in game, check the inner tag
        if (tag.NameTag is { } inner)
        {
            CheckTag(script, inner, values);
            return;
        }

        if (tag.Kind is DialogueTag.Var or DialogueTag.Switch) return;
        if (Resolve(tag, values) is not null) return;

        var message = tag.Kind switch
        {
            // the thing exists, only the property after the dot doesn't
            _ when tag.Property is not null && Resolve(tag with { Property = null }, values) is not null => $"{tag.Raw}: there's no .{tag.Property}.",
            DialogueTag.Received => $"{tag.Raw} has nothing to show: there are no items yet.",
            DialogueTag.Influence or DialogueTag.Tier => $"{tag.Raw}: the influence module is off, or {tag.Name} has no influence.",
            DialogueTag.Party or DialogueTag.Leader => $"{tag.Raw}: there's no one at that place in the party.",
            DialogueTag.Money or DialogueTag.Currency or DialogueTag.Map => $"{tag.Raw} has nothing to show.",
            _ => $"{tag.Raw}: there's no {tag.Kind} called \"{tag.Name}\"."
        };
        script.Warnings.Add(new DialogueWarning(tag.Line, message));
    }

    private static void CheckSpeaker(DialogueScript script, int line, DialogueSpeaker speaker, IDialogueValues values)
    {
        DialogueActor? actor;
        if (speaker.Tag is { } tag)
        {
            CheckTag(script, tag, values);

            // only an actor named outright can be checked, a party place changes in game
            if (tag.Kind != DialogueTag.Actor || tag.NameTag is not null || tag.Name is null) return;
            actor = values.Actor(tag.Name);
            if (actor is null) return;
        }
        else
        {
            actor = values.Actor(speaker.Name);
        }

        CheckFace(script, line, speaker, actor);
    }

    // every {face:...} in the line, against the faces its speaker has
    private static void CheckFaces(DialogueScript script, DialogueBox box, IDialogueValues values)
    {
        if (box.Speaker is not { } speaker) return;

        // only an actor named outright can be checked, a party place changes in game
        var name = speaker.Tag switch
        {
            null => speaker.Name,
            { Kind: DialogueTag.Actor, NameTag: null } tag => tag.Name,
            _ => null
        };
        if (name is null) return;

        var actor = values.Actor(name);
        if (actor is null && speaker.Tag is not null) return;
        foreach (var run in box.Runs.Where(x => x.Kind == DialogueRunKind.Face)) CheckFace(script, run.Line, speaker.WithFace(run.Text), actor);
    }

    private static void CheckFace(DialogueScript script, int line, DialogueSpeaker speaker, DialogueActor? actor)
    {
        var face = speaker.Expression ?? speaker.ExpressionNumber?.ToString(CultureInfo.InvariantCulture);
        if (actor is null)
        {
            if (face is not null)
            {
                script.Warnings.Add(new DialogueWarning(line,
                    $"\"{speaker.Name}\" isn't an actor, so *({face})* does nothing. A free speaker shows the page's face."));
            }

            return;
        }

        if (speaker.Expression is { } expression && !actor.Expressions.Contains(expression, StringComparer.OrdinalIgnoreCase))
        {
            var faces = actor.Expressions.Count == 0 ? "they have no faces yet" : $"their faces are {string.Join(", ", actor.Expressions)}";
            script.Warnings.Add(new DialogueWarning(line, $"{actor.Name} has no \"{expression}\" face ({faces})."));
        }

        if (speaker.ExpressionNumber is { } number && number > actor.Expressions.Count)
        {
            script.Warnings.Add(new DialogueWarning(line, $"{actor.Name} has {actor.Expressions.Count} faces, so there's no face {number}."));
        }
    }

    // counts get separators (1,250); names and classes are left alone
    private static bool IsNumeric(DialogueTag tag) => tag.Property is { } property
        ? property is not ("class" or "nickname")
        : tag.Kind is DialogueTag.Var or DialogueTag.Money or DialogueTag.Influence;

    private static bool IsOn(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        if (TryNumber(text, out var number)) return number != 0;
        return !text.Equals("off", StringComparison.OrdinalIgnoreCase) && !text.Equals("false", StringComparison.OrdinalIgnoreCase);
    }

    private static bool Compare(string value, string op, string other)
    {
        int order;
        if (TryNumber(value, out var a) && TryNumber(other, out var b)) order = a.CompareTo(b);
        else order = string.Compare(value.Trim(), other.Trim(), StringComparison.OrdinalIgnoreCase);

        return op switch
        {
            "==" => order == 0,
            "!=" => order != 0,
            ">" => order > 0,
            ">=" => order >= 0,
            "<" => order < 0,
            "<=" => order <= 0,
            _ => false
        };
    }

    private static bool TryNumber(string text, out decimal number) =>
        decimal.TryParse(text.Trim().Replace(",", string.Empty), NumberStyles.Number, CultureInfo.InvariantCulture, out number);

    #endregion
}
