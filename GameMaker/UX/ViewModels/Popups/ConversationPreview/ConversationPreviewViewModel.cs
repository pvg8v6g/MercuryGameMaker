using System.Collections.ObjectModel;
using GameLibrary.Commands;
using GameLibrary.Dialogue;
using GameLibrary.Enumerations;
using GameLibrary.Models.Actions;
using GameLibrary.Models.Conditions;
using GameLibrary.Models.Conversations;
using GameLibrary.Models.Fighter;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Graphics;
using GameLibrary.Services.Location;
using GameLibrary.Utilities;
using GameMaker.UX.ViewModels.Popups.DialogueEditor;
using MercuryLibrary.WinUI3Components;
using Microsoft.UI.Input;
using Windows.System;
using Windows.UI.Core;

namespace GameMaker.UX.ViewModels.Popups.ConversationPreview;

/// <summary>
/// The Conversations page's preview (DialogueSystem.md section 7): plays a conversation from the top without running the
/// game. Dialogue blocks show in the game's own box (the Dialogue editor's preview), questions are answered with the
/// keys, and the actions around them work on the same test values the Dialogue editor uses: Switch reads the answers,
/// If, Set Switch / Variable, Change and Set Influence, Random Line and Play Conversation all run. An If the preview
/// can't check (an actor in the party, a seen talk, an item) asks which way to go; anything that only does something
/// in the game (items, screen, battles) is listed as skipped.
/// </summary>
public class ConversationPreviewViewModel : PropertyChangedUpdater
{
    #region Constants

    // a talk that plays itself (or two that play each other) stops here instead of running forever
    private const int MostListsDeep = 64;

    #endregion

    #region Fields

    private readonly Conversation _conversation;
    private readonly IGameDataService _gameDataService;
    private readonly EditorDialogueValues _values;
    private readonly Random _random = new();

    // where the talk is: each list being run and the next action in it, the innermost on top
    private readonly Stack<(IList<PageAction> List, int Next)> _lists = new();

    // an If waiting for the user to say which way it goes
    private BranchAction? _pending;

    #endregion

    #region Construction

    public ConversationPreviewViewModel(
        Conversation conversation,
        IGameDataService gameDataService,
        IGraphicsService graphicsService,
        ILocationService locationService)
    {
        _conversation = conversation;
        _gameDataService = gameDataService;
        Actors = gameDataService.Actors;
        _values = new EditorDialogueValues(gameDataService, Test);
        Preview = new DialoguePreview(gameDataService, graphicsService, locationService, _values, Test) { Plays = true };
        Preview.Finished += Continue;

        Restart();
    }

    #endregion

    #region Properties

    public string Title => $"Preview: {(string.IsNullOrWhiteSpace(_conversation.Title) ? _conversation.Key : _conversation.Title)}";

    public DialoguePreview Preview { get; }

    // the same test values as the Dialogue editor, kept for the whole editor session
    public DialogueTestValues Test => DialogueTestValues.Session;

    public IReadOnlyList<Fighter> Actors { get; }

    // what happened so far, newest last
    public ObservableCollection<string> Log { get; } = [];

    public bool IsDeciding
    {
        get;
        private set => SetField(ref field, value);
    }

    public string Decision
    {
        get;
        private set => SetField(ref field, value);
    } = string.Empty;

    public bool IsOver
    {
        get;
        private set => SetField(ref field, value);
    }

    #endregion

    #region Commands

    public RelayCommand PreviewClickCommand => field ??= new RelayCommand(() =>
    {
        if (!IsDeciding && !IsOver) Preview.Advance();
    });

    // only the keys the game's box takes
    public RelayCommand<VirtualKey> PreviewKeyCommand => field ??= new RelayCommand<VirtualKey>(PreviewKey, IsPreviewKey);

    public RelayCommand RestartCommand => field ??= new RelayCommand(Restart);

    public RelayCommand TakeThenCommand => field ??= new RelayCommand(() => Decide(true));

    public RelayCommand TakeElseCommand => field ??= new RelayCommand(() => Decide(false));

    public RelayCommand AddVariableCommand => field ??= new RelayCommand(() => Test.Variables.Add(new TestVariable()));

    public RelayCommand AddSwitchCommand => field ??= new RelayCommand(() => Test.Switches.Add(new TestSwitch()));

    public RelayCommand AddRenameCommand => field ??= new RelayCommand(() => Test.Renames.Add(new TestRename { Actors = Actors, Actor = Actors.FirstOrDefault() }));

    public RelayCommand AddInfluenceCommand => field ??= new RelayCommand(() => Test.Influence.Add(new TestInfluence { Actors = Actors, Actor = Actors.FirstOrDefault() }));

    #endregion

    #region Running

    // back to the first action, with the test values as they are now
    private void Restart()
    {
        _lists.Clear();
        _pending = null;
        IsDeciding = false;
        IsOver = false;
        Log.Clear();
        Write($"Playing {_conversation.Key}.");
        _lists.Push((_conversation.Actions, 0));
        Continue();
    }

    // runs actions until one has to wait: a Dialogue block on screen, or an If asking which way to go
    private void Continue()
    {
        while (true)
        {
            if (_lists.Count == 0)
            {
                Finish("The talk is over. Restart plays it again with the test values as they are now.");
                return;
            }

            if (_lists.Count > MostListsDeep)
            {
                Finish("Stopped: the talk keeps playing itself (a Play Conversation loop).");
                return;
            }

            var (list, next) = _lists.Pop();
            if (next >= list.Count) continue;

            _lists.Push((list, next + 1));
            if (!Run(list[next])) return;
        }
    }

    // runs one action; false when it has to wait
    private bool Run(PageAction action)
    {
        switch (action)
        {
            case DialogueAction dialogue:
                return !Show(dialogue);
            case SwitchAction @switch:
                RunSwitch(@switch);
                return true;
            case BranchAction branch:
                if (Passed(branch) is { } passed)
                {
                    Write($"If {branch.ConditionType.GetDisplayName()}: {(passed ? "yes" : "no")}.");
                    Take(branch, passed);
                    return true;
                }

                Ask(branch);
                return false;
            case FlowAction flow:
                RunFlow(flow);
                return true;
            case ChangeInfluenceAction change:
                ChangeInfluence(change.ActorId, value => value + change.Amount, $"{(change.Amount >= 0 ? "+" : string.Empty)}{change.Amount}");
                return true;
            case SetInfluenceAction set:
                ChangeInfluence(set.ActorId, value => set.Mode switch
                {
                    InfluenceSetMode.AtLeast => Math.Max(value, set.Value),
                    InfluenceSetMode.AtMost => Math.Min(value, set.Value),
                    _ => set.Value
                }, $"set {set.Mode.GetDisplayName().ToLowerInvariant()} {set.Value}");
                return true;
            case RandomLineAction random:
                RunRandom(random);
                return true;
            case PlayConversationAction play:
                RunPlay(play);
                return true;
            case ExitProcessingAction:
                Write("Exit: the talk stops here.");
                _lists.Clear();
                return true;
            default:
                Write($"Skipped (only happens in the game): {action.ToString()?.Split('\n')[0]}");
                return true;
        }
    }

    // true when the block is on screen and the preview waits for it to finish
    private bool Show(DialogueAction dialogue)
    {
        var script = DialogueParser.Parse(dialogue.Script, _values);
        if (script.Boxes.Count == 0 && script.Question is null) return false;

        Test.AddUsed(script);
        Preview.IsBubble = dialogue.Style == DialogueStyle.Bubble;
        Preview.ShowLine(script, dialogue.Position, dialogue.Background, dialogue.FaceSide, null, 1);
        return true;
    }

    private void RunSwitch(SwitchAction @switch)
    {
        var value = Test.Variable(@switch.Variable ?? string.Empty);

        // a case's values may be written together ("1, 3"), as in the game
        var match = @switch.Cases.FirstOrDefault(x => x.Values
            .SelectMany(v => v.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Any(v => DialogueValues.Same(value, v)));
        var shown = value.Length > 0 ? value : "empty";

        if (match is not null)
        {
            Write($"Switch on {@switch.Variable} ({shown}): {match}.");
            _lists.Push((match.Actions, 0));
        }
        else if (@switch.HasOtherwise)
        {
            Write($"Switch on {@switch.Variable} ({shown}): Otherwise.");
            _lists.Push((@switch.OtherwiseActions, 0));
        }
        else
        {
            Write($"Switch on {@switch.Variable} ({shown}): no case matches.");
        }
    }

    private void RunFlow(FlowAction flow)
    {
        switch (flow.ConditionType)
        {
            case FlowConditionType.Switch when flow.SwitchName is { Length: > 0 } name:
                if (Test.Switches.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)) is { } row) row.On = flow.SwitchValue;
                else Test.Switches.Add(new TestSwitch { Name = name, On = flow.SwitchValue });
                Write($"Switch {name} turned {(flow.SwitchValue ? "on" : "off")}.");
                break;
            case FlowConditionType.Variable when flow.VariableName is { Length: > 0 } name:
                Test.SetVariable(name, flow.VariableValue ?? string.Empty);
                Write($"Variable {name} set to {(string.IsNullOrEmpty(flow.VariableValue) ? "empty" : flow.VariableValue)}.");
                break;
            default:
                Write($"Skipped (only happens in the game): {flow.ToString().Split('\n').Last().Trim()}");
                break;
        }
    }

    private void RunRandom(RandomLineAction random)
    {
        // a line whose condition the preview can't check is counted as allowed
        var lines = random.Lines.Where(x => x.Condition is not { } condition || Passed(condition) != false).ToList();
        if (lines.Count == 0)
        {
            Write("Random Line: no line is allowed right now.");
            return;
        }

        var line = lines[_random.Next(lines.Count)];
        Write($"Random Line: {line.Describe(random.Lines.IndexOf(line) + 1)}.");
        _lists.Push((line.Actions, 0));
    }

    private void RunPlay(PlayConversationAction play)
    {
        var keys = play.FirstMatching ? play.Keys : play.Key is { Length: > 0 } single ? [single] : [];
        foreach (var key in keys)
        {
            if (_gameDataService.Conversations.FirstOrDefault(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase)) is not { } talk)
            {
                Write($"Play Conversation: there's no conversation with the key {key}.");
                continue;
            }

            // one by key always plays; the first matching one has to pass its conditions (unknowns count as passing)
            if (play.FirstMatching && talk.Conditions.Any(x => Passed(x) == false)) continue;

            Write($"Play Conversation: {talk.Key}.");
            _lists.Push((talk.Actions, 0));
            return;
        }

        Write("Play Conversation: nothing to play.");
    }

    private void ChangeInfluence(Guid? actorId, Func<int, int> change, string what)
    {
        var actor = _gameDataService.Actors.FirstOrDefault(x => x.Guid == actorId);
        if (actor is null || _gameDataService.Relationships.For(actor.Guid) is not { } entry)
        {
            Write($"Influence {what}: {actor?.Name ?? "nobody"} has no influence (Relationships page), so nothing changed.");
            return;
        }

        var row = Test.Influence.FirstOrDefault(x => x.Actor?.Guid == actor.Guid);
        var before = row is null ? entry.Clamp(entry.Start) : entry.Clamp((int) row.Value);
        var after = entry.Clamp(change(before));
        if (row is null) Test.Influence.Add(new TestInfluence { Actors = Actors, Actor = actor, Value = after });
        else row.Value = after;

        var note = after > before ? " (approves)" : after < before ? " (disapproves)" : string.Empty;
        Write($"{actor.Name}'s influence {what}: {before} to {after}{note}.");
    }

    private void Ask(BranchAction branch)
    {
        _pending = branch;
        Decision = $"The preview can't check \"If {branch.ConditionType.GetDisplayName()}\". Which way should it go?";
        IsDeciding = true;
        Preview.Hide("Waiting for an answer: which way the If goes.");
    }

    private void Decide(bool passed)
    {
        if (_pending is not { } branch) return;

        _pending = null;
        IsDeciding = false;
        Write($"If {branch.ConditionType.GetDisplayName()}: {(passed ? "yes" : "no")} (picked).");
        Take(branch, passed);
        Continue();
    }

    private void Take(BranchAction branch, bool passed)
    {
        if (passed) _lists.Push((branch.BranchActions, 0));
        else if (branch.ElseBranch) _lists.Push((branch.ElseActions, 0));
    }

    private void Finish(string note)
    {
        IsOver = true;
        Write(note);
        Preview.Hide(note);
    }

    private void Write(string line) => Log.Add(line);

    #endregion

    #region Conditions

    // what the preview can check from the test values; null when it can't (the game knows, the preview doesn't)
    private bool? Passed(BranchAction branch) => branch.ConditionType switch
    {
        BranchConditionType.Switch => branch.SwitchConditionName is { } name && Test.Switch(name) == branch.SwitchConditionValue,
        BranchConditionType.Variable => branch.VariableConditionName is { } name
                                        && ValueComparison.Compare(Test.Variable(name), branch.VariableConditionComparison ?? Comparison.Equals, branch.VariableConditionValue),
        BranchConditionType.Influence => Influence(branch.InfluenceConditionActor) is { } value
                                         && Compare(value, branch.InfluenceConditionComparison ?? Comparison.GreaterThanOrEquals, branch.InfluenceConditionValue ?? 0),
        BranchConditionType.InfluenceTier => Tier(branch.InfluenceConditionActor) is > 0 and var tier
                                             && Compare(tier, branch.InfluenceConditionComparison ?? Comparison.GreaterThanOrEquals, branch.InfluenceConditionValue ?? 1),
        BranchConditionType.PartyHasMoney => Compare((int) Test.Money, branch.PartyHasMoneyConditionComparison, branch.PartyHasMoneyConditionValue ?? 0),
        _ => null
    };

    private bool? Passed(Condition condition) => condition switch
    {
        SwitchCondition @switch => @switch.SwitchName is { } name && Test.Switch(name) == @switch.Value,
        VariableCondition variable => variable.VariableName is { } name && ValueComparison.Compare(Test.Variable(name), variable.Comparison, variable.Value),
        InfluenceCondition influence => Influence(influence.ActorId) is { } value
                                        && ValueComparison.Compare(value.ToString(), influence.Comparison, influence.Value.ToString()),
        TierCondition tier => Tier(tier.ActorId) is > 0 and var current
                              && ValueComparison.Compare(current.ToString(), tier.Comparison, tier.Tier.ToString()),
        _ => null
    };

    // the test value, else where the actor's influence starts; null for an actor without influence
    private int? Influence(Guid? actorId)
    {
        if (actorId is not { } id || _gameDataService.Relationships.For(id) is not { } entry) return null;
        return Test.Influence.FirstOrDefault(x => x.Actor?.Guid == id) is { } row ? entry.Clamp((int) row.Value) : entry.Clamp(entry.Start);
    }

    private int Tier(Guid? actorId) =>
        actorId is { } id && _gameDataService.Relationships.For(id) is { } entry && Influence(id) is { } value
            ? GameLibrary.Models.Relationships.RelationshipEntry.TierIndex(entry.TiersFor(Test.Switch), value)
            : 0;

    private static bool Compare(int value, Comparison? comparison, int target) => comparison switch
    {
        Comparison.GreaterThan => value > target,
        Comparison.GreaterThanOrEquals => value >= target,
        Comparison.LessThan => value < target,
        Comparison.LessThanOrEquals => value <= target,
        Comparison.NotEquals => value != target,
        _ => value == target
    };

    #endregion

    #region Keys

    private void PreviewKey(VirtualKey key)
    {
        if (IsDeciding || IsOver) return;

        var shift = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift).HasFlag(CoreVirtualKeyStates.Down);
        Preview.Key(key, shift);
    }

    private static bool IsPreviewKey(VirtualKey key) => key is VirtualKey.Enter or VirtualKey.Space or VirtualKey.Escape or VirtualKey.Back
        or VirtualKey.Up or VirtualKey.Down or VirtualKey.Left or VirtualKey.Right
        or >= VirtualKey.A and <= VirtualKey.Z or >= VirtualKey.Number0 and <= VirtualKey.Number9;

    #endregion
}
