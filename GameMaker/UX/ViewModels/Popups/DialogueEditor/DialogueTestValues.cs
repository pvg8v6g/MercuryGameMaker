using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using GameLibrary.Commands;
using GameLibrary.Dialogue;
using GameLibrary.Models.Fighter;
using GameLibrary.Services.GameData;
using MercuryLibrary.WinUI3Components;

namespace GameMaker.UX.ViewModels.Popups.DialogueEditor;

/// <summary>
/// The pretend game state the Dialogue editor's preview reads (DialogueSystem.md 8.12): variables, switches, money,
/// renamed actors and influence, so every version of a line can be checked. Kept while the editor is open, so the
/// values set for one block are still there for the next. Never saved.
/// </summary>
public class DialogueTestValues : PropertyChangedUpdater
{
    #region Construction

    public DialogueTestValues()
    {
        Variables.CollectionChanged += OnRowsChanged;
        Switches.CollectionChanged += OnRowsChanged;
        Renames.CollectionChanged += OnRowsChanged;
        Influence.CollectionChanged += OnRowsChanged;
    }

    #endregion

    #region Events

    /// <summary>Any value changed: the preview draws again.</summary>
    public event EventHandler? Changed;

    #endregion

    #region Properties

    // one set for the whole editor session
    public static DialogueTestValues Session { get; } = new();

    public ObservableCollection<TestVariable> Variables { get; } = [];

    public ObservableCollection<TestSwitch> Switches { get; } = [];

    public ObservableCollection<TestRename> Renames { get; } = [];

    public ObservableCollection<TestInfluence> Influence { get; } = [];

    public double Money
    {
        get;
        set
        {
            if (double.IsNaN(value) || !SetField(ref field, value)) return;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    #endregion

    #region Methods

    public string Variable(string name) =>
        Variables.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase))?.Value ?? string.Empty;

    public bool Switch(string name) =>
        Switches.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase))?.On ?? false;

    public void SetVariable(string name, string value)
    {
        if (Variables.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)) is { } row) row.Value = value;
        else Variables.Add(new TestVariable { Name = name, Value = value });
    }

    /// <summary>Adds a row for each variable and switch a script reads that isn't listed yet, so they can be set.</summary>
    public void AddUsed(DialogueScript script)
    {
        foreach (var tag in Tags(script))
        {
            if (tag is not { Name: { Length: > 0 } name }) continue;
            if (tag.Kind == DialogueTag.Var && !Variables.Any(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                Variables.Add(new TestVariable { Name = name });
            }
            else if (tag.Kind == DialogueTag.Switch && !Switches.Any(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                Switches.Add(new TestSwitch { Name = name });
            }
        }

        if (script.Question?.Variable is { Length: > 0 } variable && !Variables.Any(x => string.Equals(x.Name, variable, StringComparison.OrdinalIgnoreCase)))
        {
            Variables.Add(new TestVariable { Name = variable });
        }
    }

    #endregion

    #region Private Methods

    // every tag in the script: in the lines, the options, their conditions and a Text question's starting text
    private static IEnumerable<DialogueTag> Tags(DialogueScript script)
    {
        var runs = script.Boxes.SelectMany(x => x.Runs);
        if (script.Question is { } question)
        {
            runs = runs.Concat(question.StartsWith).Concat(question.Options.SelectMany(x => x.Runs));
            foreach (var condition in question.Options.Select(x => x.Condition).OfType<DialogueCondition>()) yield return condition.Tag;
        }

        foreach (var run in runs)
        {
            if (run.Tag is not { } tag) continue;
            yield return tag;
            if (tag.NameTag is { } inner) yield return inner;
        }
    }

    private void OnRowsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        // each row removes itself from its list
        foreach (var row in e.NewItems?.OfType<TestRow>() ?? [])
        {
            var list = (System.Collections.IList) sender!;
            row.RemoveCommand = new RelayCommand(() => list.Remove(row));
        }

        foreach (var row in e.NewItems?.OfType<INotifyPropertyChanged>() ?? []) row.PropertyChanged += OnRowChanged;
        foreach (var row in e.OldItems?.OfType<INotifyPropertyChanged>() ?? []) row.PropertyChanged -= OnRowChanged;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e) => Changed?.Invoke(this, EventArgs.Empty);

    #endregion
}

/// <summary>A row in the test values, with the button that removes it.</summary>
public abstract class TestRow : PropertyChangedUpdater
{
    public RelayCommand? RemoveCommand { get; set; }
}

public class TestVariable : TestRow
{
    public string Name
    {
        get;
        set => SetField(ref field, value);
    } = string.Empty;

    public string Value
    {
        get;
        set => SetField(ref field, value);
    } = string.Empty;
}

public class TestSwitch : TestRow
{
    public string Name
    {
        get;
        set => SetField(ref field, value);
    } = string.Empty;

    public bool On
    {
        get;
        set => SetField(ref field, value);
    }
}

public class TestRename : TestRow
{
    // the actors to pick from
    public IReadOnlyList<Fighter> Actors { get; init; } = [];

    public Fighter? Actor
    {
        get;
        set => SetField(ref field, value);
    }

    public string Name
    {
        get;
        set => SetField(ref field, value);
    } = string.Empty;
}

public class TestInfluence : TestRow
{
    // the actors to pick from
    public IReadOnlyList<Fighter> Actors { get; init; } = [];

    public Fighter? Actor
    {
        get;
        set => SetField(ref field, value);
    }

    public double Value
    {
        get;
        set => SetField(ref field, double.IsNaN(value) ? 0 : value);
    }
}

/// <summary>
/// The editor's answers to value tags: the database, with the test values standing in for the game state. The party
/// is the game's starting party; a renamed actor shows their test name.
/// </summary>
public class EditorDialogueValues(IGameDataService gameDataService, DialogueTestValues test) : DialogueValuesBase(gameDataService)
{
    protected override string Variable(string name) => test.Variable(name);

    protected override bool Switch(string name) => test.Switch(name);

    protected override int Money => (int) test.Money;

    // the preview's party has one of everything
    protected override int Count(Guid item) => 1;

    protected override IReadOnlyList<Guid> Party => GameData.GameStart.Party;

    protected override string? MapName => "Map Name";

    // the preview pretends the first item was just given, one of it
    protected override IReadOnlyList<(Guid Item, int Amount)> Received => AllItems().FirstOrDefault() is { } item ? [(item.Guid, 1)] : [];

    protected override Fighter Current(Fighter actor) => actor;

    public override string NameOf(Fighter actor) =>
        test.Renames.FirstOrDefault(x => x.Actor?.Guid == actor.Guid && x.Name.Length > 0)?.Name ?? actor.Name;

    // the test value when there is one, else where the actor's influence starts; nothing for an actor without influence
    protected override DialogueValue? Influence(string? name) =>
        TestInfluence(name) is { } value ? new DialogueValue(value.ToString()) : null;

    protected override DialogueValue? Tier(string? name) =>
        Database(name) is { } actor && GameData.Relationships.For(actor.Guid) is { } entry && TestInfluence(name) is { } value
            && GameLibrary.Models.Relationships.RelationshipEntry.TierName(entry.TiersFor(test.Switch), value) is { Length: > 0 } tier
            ? new DialogueValue(tier)
            : null;

    private int? TestInfluence(string? name)
    {
        if (Database(name) is not { } actor || GameData.Relationships.For(actor.Guid) is not { } entry) return null;
        return test.Influence.FirstOrDefault(x => x.Actor?.Guid == actor.Guid) is { } row ? entry.Clamp((int) row.Value) : entry.Clamp(entry.Start);
    }
}
