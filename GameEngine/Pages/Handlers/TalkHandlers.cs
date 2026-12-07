using GameEngine.Services.Conditions;
using GameEngine.Services.GameState;
using GameEngine.Services.Talk;
using GameLibrary.Models.Actions;

namespace GameEngine.Pages.Handlers;

/// <summary>
/// Talk (DialogueSystem.md 6): plays what the talk board picks for the actor: their best ready talk (marked seen when it
/// runs to its end, and counted as their one new talk), the refusal of one they won't have yet, or their idle talk.
/// Nothing plays when they have nothing to say, or where talking is blocked.
/// </summary>
public class TalkHandler(TalkBoardService talkBoardService, ConversationService conversationService) : ActionHandler<TalkAction>
{
    protected override ActionResult Start(PageRun run, TalkAction action)
    {
        if (action.ActorId is not { } actor || talkBoardService.IsBlocked || talkBoardService.Pick(actor) is not { } choice) return ActionResult.Done;

        if (choice.Refusal) conversationService.PlayRefusal(run, choice.Conversation);
        else conversationService.Play(run, choice.Conversation, () => talkBoardService.Played(actor, choice.Conversation));
        return ActionResult.Done;
    }
}

/// <summary>Location Tag: turns a tag on wherever the player goes, or takes one a page turned on away again.</summary>
public class LocationTagHandler(IGameStateService gameStateService) : ActionHandler<LocationTagAction>
{
    protected override ActionResult Start(PageRun run, LocationTagAction action)
    {
        if (string.IsNullOrWhiteSpace(action.Tag)) return ActionResult.Done;

        if (action.Add) gameStateService.LocationTagsAdded.Add(action.Tag.Trim());
        else gameStateService.LocationTagsAdded.Remove(action.Tag.Trim());
        return ActionResult.Done;
    }
}

/// <summary>Refresh Talk Board: everyone may offer their next new talk again (resting).</summary>
public class RefreshTalkBoardHandler(TalkBoardService talkBoardService) : ActionHandler<RefreshTalkBoardAction>
{
    protected override ActionResult Start(PageRun run, RefreshTalkBoardAction action)
    {
        talkBoardService.Refresh();
        return ActionResult.Done;
    }
}

/// <summary>
/// Random Line: runs one of its lines, picked at random from those whose condition passes (checked against the page's
/// entity, like page conditions). The line picked last time isn't picked again while another one can be, so idle
/// chatter doesn't repeat itself. Nothing runs when no line can be picked.
/// </summary>
public class RandomLineHandler(IConditionService conditionService) : ActionHandler<RandomLineAction>
{
    // the line each Random Line played last, for this session
    private readonly Dictionary<Guid, RandomLine> _last = [];

    protected override ActionResult Start(PageRun run, RandomLineAction action)
    {
        var lines = action.Lines.Where(x => x.Condition is null || conditionService.Passed(x.Condition, run.Entity)).ToList();
        if (lines.Count > 1 && _last.TryGetValue(action.Guid, out var last)) lines.Remove(last);
        if (lines.Count == 0) return ActionResult.Done;

        var line = lines[Random.Shared.Next(lines.Count)];
        _last[action.Guid] = line;
        if (line.Actions.Count > 0) run.Lists.Push(new ActionList(line.Actions));
        return ActionResult.Done;
    }
}
