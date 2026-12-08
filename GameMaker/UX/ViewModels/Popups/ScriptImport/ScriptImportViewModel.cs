using System.Collections.ObjectModel;
using System.ComponentModel;
using GameLibrary.Commands;
using GameLibrary.Dialogue.Scripts;
using GameLibrary.Models.Conversations;
using MercuryLibrary.WinUI3Components;

namespace GameMaker.UX.ViewModels.Popups.ScriptImport;

/// <summary>
/// The Import Script popup (DialogueSystem.md section 7, Script import): every talk the script holds, ticked to come
/// in when it's new, and unticked when the game already has a talk with its key (that one is replaced only when the
/// writer ticks it, after seeing what changes). The picked talk shows its warnings and, line by line in script form,
/// what the game has now against what the script brings. Nothing changes until Import.
/// </summary>
public class ScriptImportViewModel : PropertyChangedUpdater
{
    #region Construction

    public ScriptImportViewModel(GameLibrary.Dialogue.Scripts.ScriptImport result, string fileName, IReadOnlyList<Conversation> game, ScriptContext context)
    {
        Title = $"Import Script: {fileName}";

        var exporter = new ScriptExporter(context);
        foreach (var talk in result.Talks)
        {
            var existing = game.FirstOrDefault(x => x.Key.Equals(talk.Key, StringComparison.OrdinalIgnoreCase));
            var after = exporter.ExportOne(talk);
            var before = existing is null ? null : exporter.ExportOne(existing);
            var warnings = result.Warnings.Where(x => x.Key == talk.Key).Select(x => $"Line {x.Line}: {x.Message}").ToList();

            var row = new ScriptImportRow(talk, existing, warnings, ScriptDiff.Lines(before, after), before == after);
            row.PropertyChanged += OnRowChanged;
            Rows.Add(row);
        }

        // what isn't about one talk: the file's own warnings, and notes such as the keys made up for scene payoffs
        foreach (var note in result.Notes.Where(x => !x.IsWarning || x.Key is null || Rows.All(r => r.Key != x.Key)))
        {
            FileNotes.Add(note.IsWarning ? $"Line {note.Line}: {note.Message}" : note.Message);
        }

        SelectedIndex = Rows.Count > 0 ? 0 : -1;
    }

    #endregion

    #region Properties

    public string Title { get; }

    public ObservableCollection<ScriptImportRow> Rows { get; } = [];

    public ObservableCollection<string> FileNotes { get; } = [];

    public bool HasFileNotes => FileNotes.Count > 0;

    public bool HasNoTalks => Rows.Count == 0;

    public int SelectedIndex
    {
        get;
        set
        {
            if (!SetField(ref field, value)) return;
            OnPropertyChanged(nameof(Selected));
            OnPropertyChanged(nameof(HasSelected));
        }
    } = -1;

    public ScriptImportRow? Selected => SelectedIndex >= 0 && SelectedIndex < Rows.Count ? Rows[SelectedIndex] : null;

    public bool HasSelected => Selected is not null;

    // "28 talks: 3 new, 2 changed, 23 already in the game, with 1 warning."
    public string Summary
    {
        get
        {
            if (Rows.Count == 0) return "The script has no talks: each starts with ## Title and a `key` line under it.";

            List<string> parts = [];
            var fresh = Rows.Count(x => x.Existing is null);
            var changed = Rows.Count(x => x is { Existing: not null, IsSame: false });
            var same = Rows.Count(x => x.IsSame);
            if (fresh > 0) parts.Add($"{fresh} new");
            if (changed > 0) parts.Add($"{changed} changed");
            if (same > 0) parts.Add($"{same} already in the game");

            var warnings = Rows.Sum(x => x.Warnings.Count) + FileNotes.Count(x => x.StartsWith("Line "));
            var tail = warnings switch { 0 => ".", 1 => ", with 1 warning.", _ => $", with {warnings} warnings." };
            return $"{Rows.Count} {(Rows.Count == 1 ? "talk" : "talks")}: {string.Join(", ", parts)}{tail}";
        }
    }

    // the Import button says how many talks it brings in
    public string ImportText => Rows.Count(x => x.Include) switch
    {
        0 => "Import nothing",
        1 => "Import 1 talk",
        var count => $"Import {count} talks"
    };

    public IEnumerable<ScriptImportRow> Chosen => Rows.Where(x => x.Include);

    #endregion

    #region Commands

    // every talk that would change something, the changed ones included
    public RelayCommand TickAllCommand => field ??= new RelayCommand(() =>
    {
        foreach (var row in Rows.Where(x => x.CanInclude)) row.Include = true;
    });

    public RelayCommand TickNewCommand => field ??= new RelayCommand(() =>
    {
        foreach (var row in Rows) row.Include = row.Existing is null;
    });

    public RelayCommand TickNoneCommand => field ??= new RelayCommand(() =>
    {
        foreach (var row in Rows) row.Include = false;
    });

    #endregion

    #region Private Methods

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ScriptImportRow.Include)) OnPropertyChanged(nameof(ImportText));
    }

    #endregion
}

/// <summary>
/// A talk in the script: whether it's new, replaces one the game has, or matches it already; whether it's ticked to
/// come in; its warnings; and the line-by-line difference from the game's version.
/// </summary>
public class ScriptImportRow(Conversation talk, Conversation? existing, IReadOnlyList<string> warnings, IReadOnlyList<DiffLine> diff, bool same) : PropertyChangedUpdater
{
    public Conversation Talk => talk;

    public Conversation? Existing => existing;

    public string Key => talk.Key;

    public string Title => talk.Title;

    public string Kind => talk.Kind.ToString();

    public bool IsSame => same;

    // new talks come in unless the writer unticks them; a talk the game has is only replaced when ticked
    public bool Include
    {
        get;
        set => SetField(ref field, value && CanInclude);
    } = existing is null;

    public bool CanInclude => !same;

    public string Status => existing is null ? "New" : same ? "Already in the game" : "Replaces the game's";

    public string Explanation => existing is null
        ? "The game has no talk with this key, so this one is added."
        : same
            ? "The game's talk with this key is already the same, so there's nothing to import."
            : "The game already has a talk with this key. Ticked, it's replaced by the script's version: red lines go, green lines come in. Anything only the editor can hold (a non-default block setting, an action a script can't say) is lost.";

    public IReadOnlyList<string> Warnings => warnings;

    public bool HasWarnings => warnings.Count > 0;

    public string WarningCount => warnings.Count == 1 ? "1 warning" : $"{warnings.Count} warnings";

    public IReadOnlyList<DiffLine> Diff => diff;
}

// a line of the difference: Added when only the script has it, Removed when only the game does
public sealed record DiffLine(string Text, bool Added, bool Removed)
{
    public string Mark => Added ? "+" : Removed ? "−" : " ";

    public bool Changed => Added || Removed;
}

/// <summary>
/// The line-by-line difference between two versions of a talk, both written as script, by their longest common run of
/// lines. A new talk is all added lines.
/// </summary>
public static class ScriptDiff
{
    public static IReadOnlyList<DiffLine> Lines(string? before, string after)
    {
        var a = Split(before ?? string.Empty);
        var b = Split(after);
        if (before is null) return [.. b.Select(x => new DiffLine(x, true, false))];

        // longest common subsequence, from the end, so the walk below reads forwards
        var common = new int[a.Length + 1, b.Length + 1];
        for (var i = a.Length - 1; i >= 0; i--)
        {
            for (var j = b.Length - 1; j >= 0; j--)
            {
                common[i, j] = a[i] == b[j] ? common[i + 1, j + 1] + 1 : Math.Max(common[i + 1, j], common[i, j + 1]);
            }
        }

        List<DiffLine> lines = [];
        int x = 0, y = 0;
        while (x < a.Length && y < b.Length)
        {
            if (a[x] == b[y])
            {
                lines.Add(new DiffLine(a[x], false, false));
                x++;
                y++;
            }
            else if (common[x + 1, y] >= common[x, y + 1]) lines.Add(new DiffLine(a[x++], false, true));
            else lines.Add(new DiffLine(b[y++], true, false));
        }
        while (x < a.Length) lines.Add(new DiffLine(a[x++], false, true));
        while (y < b.Length) lines.Add(new DiffLine(b[y++], true, false));
        return lines;
    }

    private static string[] Split(string text) => text.Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
}
