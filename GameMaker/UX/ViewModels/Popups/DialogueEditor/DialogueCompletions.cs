using System.Text.RegularExpressions;
using GameLibrary.Dialogue;
using GameLibrary.Models;
using GameLibrary.Models.Fighter;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Location;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace GameMaker.UX.ViewModels.Popups.DialogueEditor;

/// <summary>One thing the autocomplete offers: what it shows, a note beside it, and the text it puts in.</summary>
public class DialogueSuggestion(string text, string detail, string insert, ImageSource? face = null)
{
    public string Text => text;

    public string Detail => detail;

    public string Insert => insert;

    public ImageSource? Face => face;

    public bool HasFace => face is not null;
}

/// <summary>What to offer at the caret: the suggestions and the text before the caret they replace.</summary>
public sealed record DialogueCompletion(int Start, int Length, IReadOnlyList<DialogueSuggestion> Suggestions);

/// <summary>
/// The Dialogue editor's autocomplete (DialogueSystem.md 8.12): actor names after ** (or at the start of a new
/// paragraph), the speaker's expressions with a picture of each face after *(, tag kinds and then the database's
/// names after {, and the variables already used in the game after a question's backtick.
/// </summary>
public partial class DialogueCompletions(IGameDataService gameDataService, ILocationService locationService, EditorDialogueValues values, DialogueTestValues test)
{
    #region Constants

    private const int MaxSuggestions = 40;

    private static readonly string[] Properties = ["nickname", "level", "class", "life", "maxlife", "mana", "maxmana", "exp"];

    private static readonly (string Kind, string Detail)[] Kinds =
    [
        ("var", "a variable's value"),
        ("switch", "on or off, or your own words"),
        ("actor", "an actor's name or stat"),
        ("party", "a party member by place"),
        ("leader", "the party leader"),
        ("item", "an item's name and icon, or count"),
        ("received", "the items just given, with their icons"),
        ("money", "the party's money"),
        ("currency", "the money's name"),
        ("arte", "an arte's name and icon"),
        ("state", "a state's name and icon"),
        ("enemy", "an enemy's name"),
        ("class", "a class name"),
        ("map", "this map's name"),
        ("influence", "an actor's influence"),
        ("tier", "an actor's influence tier"),
        ("color", "coloured text, up to {/color}"),
        ("big", "bigger text, up to {/big}"),
        ("small", "smaller text, up to {/small}"),
        ("slow", "slower typing, up to {/slow}"),
        ("fast", "faster typing, up to {/fast}"),
        ("pause", "a short pause, or pause:1.5"),
        ("wait", "waits for the key"),
        ("face", "changes the speaker's face from here"),
        ("auto", "the box moves on by itself"),
        ("if", "only shows the option when…"),
        ("default", "the option the cursor starts on")
    ];

    // these take a name after a colon, the rest are whole
    private static readonly HashSet<string> TakesName = ["var", "switch", "actor", "party", "item", "arte", "state", "enemy", "class", "influence", "tier", "color", "face", "if"];

    #endregion

    #region Fields

    private readonly Dictionary<string, ImageSource> _faces = [];
    private string[]? _variables;
    private string[]? _switches;

    #endregion

    #region Patterns

    [GeneratedRegex(@"^\s*\*\*(?:Choose|Number|Text|Item):\*\*[^`]*`(?<partial>[^`]*)$")]
    private static partial Regex VariablePattern();

    // after a | on a question line: its settings, or who answers
    [GeneratedRegex(@"^\s*\*\*(?<kind>Choose|Number|Text|Item):\*\*\s*`[^`]*`.*[|·]\s*(?<partial>[^|·(]*)$", RegexOptions.IgnoreCase)]
    private static partial Regex QuestionSettingPattern();

    // the face of the one answering: | Tavren (
    [GeneratedRegex(@"^\s*\*\*(?:Choose|Number|Text|Item):\*\*.*[|·]\s*(?<name>\p{Lu}[^|·(){}]*?)\s*\((?<partial>[^),]*)$", RegexOptions.IgnoreCase)]
    private static partial Regex ChooserExpressionPattern();

    [GeneratedRegex(@"^\s*\*\*(?<name>[^*]+?)\*\*\s*\*?\((?<partial>[^),]*)$")]
    private static partial Regex ExpressionPattern();

    [GeneratedRegex(@"^\s*(?<name>\p{Lu}[^:*(){}]{0,40}?)\s*\((?<partial>[^),]*)$")]
    private static partial Regex ShorthandExpressionPattern();

    // {face:partial  the speaker's faces
    [GeneratedRegex(@"\{\s*face:(?<partial>[^{}]*)$", RegexOptions.IgnoreCase)]
    private static partial Regex FaceTagPattern();

    // who a paragraph's first line is said by: **Rusk**, **Rusk:** or Rusk (
    [GeneratedRegex(@"^\s*(?:\*\*(?<name>[^*:]+):?\*\*|(?<name>\p{Lu}[^:*(){}]{0,40}?)\s*\()")]
    private static partial Regex ParagraphSpeakerPattern();

    [GeneratedRegex(@"^\s*\*\*(?<partial>[^*]*)$")]
    private static partial Regex SpeakerPattern();

    [GeneratedRegex(@"^(?<partial>\p{Lu}\p{L}*)$")]
    private static partial Regex ParagraphStartPattern();

    #endregion

    #region Methods

    /// <summary>What to offer for the text before the caret, or null for nothing.</summary>
    public DialogueCompletion? Find(string text, int caret)
    {
        caret = Math.Clamp(caret, 0, text.Length);
        var lineStart = text.LastIndexOf('\n', Math.Max(0, caret - 1)) + 1;
        if (caret == 0) lineStart = 0;
        var prefix = text[lineStart..caret];
        var after = caret < text.Length ? text[caret..] : string.Empty;

        if (VariablePattern().Match(prefix) is { Success: true } variable)
        {
            var partial = variable.Groups["partial"].Value;
            var close = after.StartsWith('`') ? string.Empty : "`";
            return Result(caret, partial, VariableNames().Select(x => new DialogueSuggestion(x, "variable", x + close)));
        }

        if (FaceTagPattern().Match(prefix) is { Success: true } face)
        {
            if (ParagraphSpeaker(text, lineStart) is not { } name) return null;
            return Expressions(name, face.Groups["partial"].Value, caret, after.StartsWith('}') ? string.Empty : "}");
        }

        if (TagStart(prefix) is { } tagStart) return Tag(prefix[(tagStart + 1)..], caret, after);

        if (ChooserExpressionPattern().Match(prefix) is { Success: true } chooser)
        {
            var close = after.StartsWith(')') ? string.Empty : ")";
            return Expressions(chooser.Groups["name"].Value, chooser.Groups["partial"].Value, caret, close);
        }

        if (QuestionSettingPattern().Match(prefix) is { Success: true } setting)
        {
            var space = prefix.EndsWith('|') || prefix.EndsWith('·') ? " " : string.Empty;
            return Result(caret, setting.Groups["partial"].Value, QuestionSettings(setting.Groups["kind"].Value)
                .Select(x => new DialogueSuggestion(x.Text, x.Detail, space + x.Insert, x.Face)));
        }

        if (ExpressionPattern().Match(prefix) is { Success: true } bold)
        {
            var close = after.StartsWith(')') ? string.Empty : ")*: ";
            return Expressions(bold.Groups["name"].Value, bold.Groups["partial"].Value, caret, close);
        }

        if (ShorthandExpressionPattern().Match(prefix) is { Success: true } shorthand && values.Database(shorthand.Groups["name"].Value.Trim()) is not null)
        {
            var close = after.StartsWith(')') ? string.Empty : "): ";
            return Expressions(shorthand.Groups["name"].Value, shorthand.Groups["partial"].Value, caret, close);
        }

        if (SpeakerPattern().Match(prefix) is { Success: true } speaker)
        {
            var partial = speaker.Groups["partial"].Value;
            var close = after.StartsWith("**") ? string.Empty : "** ";
            return Result(caret, partial, Speakers().Select(x => new DialogueSuggestion(x.Text, x.Detail, x.Insert + close)));
        }

        // a capital at the start of a new paragraph: an actor's name as the speaker
        if (ParagraphStartPattern().Match(prefix) is { Success: true } start && StartsParagraph(text, lineStart))
        {
            var partial = start.Groups["partial"].Value;
            var actors = gameDataService.Actors.Where(x => x.Name.StartsWith(partial, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (actors.Length == 0) return null;
            return new DialogueCompletion(caret - partial.Length, partial.Length, [.. actors.Select(x => new DialogueSuggestion(x.Name, "speaker", $"**{x.Name}** "))]);
        }

        return null;
    }

    /// <summary>Forgets the variable and switch names, so names added since show up.</summary>
    public void Reset()
    {
        _variables = null;
        _switches = null;
    }

    #endregion

    #region Private Methods

    // the last { before the caret that isn't closed yet
    private static int? TagStart(string prefix)
    {
        var open = prefix.LastIndexOf('{');
        if (open < 0 || prefix.IndexOf('}', open) >= 0) return null;
        return open;
    }

    private DialogueCompletion? Tag(string partial, int caret, string after)
    {
        var close = after.StartsWith('}') ? string.Empty : "}";

        // {actor:Rusk.  and {Rusk.  properties
        var colon = partial.IndexOf(':');
        var dot = partial.LastIndexOf('.');
        if (dot > 0 && (colon > 0 ? dot > colon : values.Database(partial[..dot]) is not null))
        {
            var property = partial[(dot + 1)..];
            var names = Properties.Concat(gameDataService.Attributes.Select(x => x.Name.ToLowerInvariant()));
            return Result(caret, property, names.Select(x => new DialogueSuggestion(x, "property", x + close)));
        }

        // {kind:partial  names
        if (colon > 0)
        {
            var kind = partial[..colon].Trim().ToLowerInvariant();
            var name = partial[(colon + 1)..];
            return Result(caret, name, Names(kind).Select(x => new DialogueSuggestion(x.Text, x.Detail, x.Insert + close)));
        }

        // {partial  kinds, and actors by name ({Rusk})
        var kinds = Kinds.Select(x => new DialogueSuggestion(x.Kind, x.Detail, x.Kind + (TakesName.Contains(x.Kind) ? (x.Kind == "if" ? " " : ":") : close)));
        var actors = gameDataService.Actors.Select(x => new DialogueSuggestion(x.Name, "actor's name", x.Name + close));
        var nicknames = gameDataService.Actors
            .Where(x => !string.IsNullOrWhiteSpace(x.Nickname))
            .Select(x => new DialogueSuggestion($"{x.Name}.nickname", x.Nickname, $"{x.Name}.nickname{close}"));
        return Result(caret, partial, kinds.Concat(actors).Concat(nicknames));
    }

    private IEnumerable<DialogueSuggestion> Names(string kind) => kind switch
    {
        DialogueTag.Var => VariableNames().Select(x => new DialogueSuggestion(x, "variable", x)),
        DialogueTag.Switch => SwitchNames().Select(x => new DialogueSuggestion(x, "switch", x)),
        DialogueTag.Actor or DialogueTag.Influence or DialogueTag.Tier => Actors(),
        DialogueTag.Party => Enumerable.Range(1, 4).Select(x => new DialogueSuggestion(x.ToString(), x == 1 ? "the leader" : $"place {x}", x.ToString())),
        DialogueTag.Item => Named(values.AllItems()),
        DialogueTag.Arte => Named(gameDataService.Artes),
        DialogueTag.State => Named(gameDataService.States),
        DialogueTag.Enemy => Named(gameDataService.Enemies),
        DialogueTag.Class => Named(gameDataService.Disciplines),
        "color" => DialoguePalette.From(gameDataService.GameSettings).Colors.Keys.Select(x => new DialogueSuggestion(x, "colour", x)),
        _ => []
    };

    private IEnumerable<DialogueSuggestion> Actors() => gameDataService.Actors.Select(x => new DialogueSuggestion(x.Name, $"actor {x.Id}", x.Name));

    private static IEnumerable<DialogueSuggestion> Named(IEnumerable<BaseModel> models) =>
        models.Where(x => x.Name.Length > 0).Select(x => new DialogueSuggestion(x.Name, $"Id {x.Id}", x.Name));

    // what can follow a | on a question line
    private IEnumerable<DialogueSuggestion> QuestionSettings(string kind)
    {
        List<DialogueSuggestion> settings = [new("cancel", "Escape cancels it and stores 0", "cancel")];
        switch (kind.ToLowerInvariant())
        {
            case "number":
                settings.Add(new("3 digits", "how many digits", "3 digits"));
                break;
            case "text":
                settings.Add(new("12 letters", "how long it can be", "12 letters"));
                settings.Add(new("starts", "text filled in to begin with", "starts "));
                break;
            case "item":
                settings.Add(new("consumables", "only things to use", "consumables"));
                settings.Add(new("ingredients", "only ingredients", "ingredients"));
                settings.Add(new("materials", "only materials", "materials"));
                settings.Add(new("equipment", "only weapons and armour", "equipment"));
                break;
        }

        // who answers: picking a name opens their faces
        settings.Add(new("no face", "nobody's face shows while answering", "no face"));
        settings.AddRange(gameDataService.Actors.Select(x => new DialogueSuggestion(x.Name, "answers, with their face", x.Name + " (")));
        settings.Add(new("{party:2}", "the second in the party answers", "{party:2}"));
        return settings;
    }

    private IEnumerable<DialogueSuggestion> Speakers() =>
        gameDataService.Actors.Select(x => new DialogueSuggestion(x.Name, "actor", x.Name))
            .Append(new DialogueSuggestion("{leader}", "whoever leads the party", "{leader}"))
            .Append(new DialogueSuggestion("{party:2}", "the second in the party", "{party:2}"));

    // the speaker's faces, each with its picture
    private DialogueCompletion? Expressions(string name, string partial, int caret, string close)
    {
        if (values.Database(name.Trim()) is not { } actor || actor.FaceExpressions.Count == 0) return null;
        var suggestions = actor.FaceExpressions.Select((x, i) => new DialogueSuggestion(x.Name, $"{i + 1}", x.Name + close, Face(x)));
        return Result(caret, partial, suggestions);
    }

    private ImageSource? Face(FaceExpression face)
    {
        if (face.Image is not { Length: > 0 } image || locationService.GameDirectory is not { } game) return null;
        var path = Path.Combine(game, image);
        if (_faces.TryGetValue(path, out var cached)) return cached;
        if (!File.Exists(path)) return null;

        var picture = new BitmapImage { DecodePixelWidth = 64, UriSource = new Uri(path) };
        _faces[path] = picture;
        return picture;
    }

    private string[] VariableNames() => _variables ??=
        [.. GameNames.Variables(gameDataService).Concat(test.Variables.Select(x => x.Name)).Where(x => x.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase)];

    private string[] SwitchNames() => _switches ??=
        [.. GameNames.Switches(gameDataService).Concat(test.Switches.Select(x => x.Name)).Where(x => x.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase)];

    // names starting with what's typed first, then names holding it
    private static DialogueCompletion? Result(int caret, string partial, IEnumerable<DialogueSuggestion> suggestions)
    {
        var typed = partial.Trim();
        var all = suggestions.ToArray();
        var starts = all.Where(x => x.Text.StartsWith(typed, StringComparison.OrdinalIgnoreCase));
        var holds = all.Where(x => !x.Text.StartsWith(typed, StringComparison.OrdinalIgnoreCase) && x.Text.Contains(typed, StringComparison.OrdinalIgnoreCase));
        var found = starts.Concat(holds).Take(MaxSuggestions).ToArray();

        // nothing to offer, or the only one is exactly what's typed
        if (found.Length == 0 || (found.Length == 1 && string.Equals(found[0].Text, typed, StringComparison.OrdinalIgnoreCase))) return null;
        return new DialogueCompletion(caret - partial.Length, partial.Length, found);
    }

    // the name at the start of the paragraph this line is in
    private static string? ParagraphSpeaker(string text, int lineStart)
    {
        while (!StartsParagraph(text, lineStart)) lineStart = lineStart < 2 ? 0 : text.LastIndexOf('\n', lineStart - 2) + 1;

        var end = text.IndexOf('\n', lineStart);
        var line = end < 0 ? text[lineStart..] : text[lineStart..end];
        return ParagraphSpeakerPattern().Match(line) is { Success: true } speaker ? speaker.Groups["name"].Value : null;
    }

    // the line starts the text, or comes after a blank line
    private static bool StartsParagraph(string text, int lineStart)
    {
        if (lineStart == 0) return true;
        var previousEnd = lineStart - 1;
        var previousStart = text.LastIndexOf('\n', Math.Max(0, previousEnd - 1)) + 1;
        if (previousEnd == 0) previousStart = 0;
        return text[previousStart..previousEnd].Trim().Length == 0;
    }

    #endregion
}
