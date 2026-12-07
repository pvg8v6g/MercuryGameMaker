using GameEngine.Models;
using GameEngine.Services.Conditions;
using GameEngine.Services.GameState;
using GameLibrary.Enumerations;
using GameLibrary.Models.Conditions;
using GameLibrary.Models.Conversations;
using GameLibrary.Services.GameData;

namespace GameEngine.Services.Talk;

/// <summary>Where a talk stands right now (DialogueSystem.md 4).</summary>
public enum TalkState
{
    // seen (and not repeatable), or past its expiry: gone for good
    Expired,

    // not unlocked yet: its conditions, people or place don't match (it may unlock later)
    Hidden,

    // unlocked, but the character won't have it yet: their refusal plays instead
    Refused,

    // ready to play
    Ready
}

/// <summary>
/// Why a talk stands where it does, for the Talk Check panel: its state, the reason in words, and whether it's the one
/// that plays when the player talks to its owner now.
/// </summary>
public sealed record TalkReport(Conversation Conversation, TalkState State, string Reason, bool PlaysNext);

/// <summary>What the talk board picked for a character: the talk, and whether only its refusal plays.</summary>
public sealed record TalkChoice(Conversation Conversation, bool Refusal, bool Idle);

/// <summary>
/// The talk board (DialogueSystem.md 6): answers "the player wants to talk to this character, what plays?". Their best
/// Ready talk (highest priority, then the one written first), else the refusal of their best Refused talk, else their
/// idle talk. With one new talk at a time on, a character who has had their new talk offers nothing new (and no
/// refusals) until the board is refreshed or the chapter variable changes. Worked out when asked, never every update.
/// Runs on the game loop.
/// </summary>
public class TalkBoardService(
    IGameDataService gameDataService,
    IGameStateService gameStateService,
    IConditionService conditionService,
    LocationTagService locationTagService)
{
    #region Properties

    // on while any conversation belongs to someone
    public bool IsOn => gameDataService.Conversations.Any(x => x.Owner is not null);

    // talking is blocked where the no-talk tag is on (cutscenes, boss rooms)
    public bool IsBlocked => locationTagService.IsOn(gameDataService.Relationships.NoTalkTag);

    #endregion

    #region Methods

    /// <summary>Where a talk stands now. Idle talks are never Expired by being seen.</summary>
    public TalkState State(Conversation conversation) => State(conversation, Context());

    /// <summary>What plays when the player talks to the actor, or null when they have nothing at all to say.</summary>
    public TalkChoice? Pick(Guid actor)
    {
        if (Context() is not { } context) return null;

        // the talks only: FirstOrDefault on the (talk, state) pairs would give an empty pair, never null, when none match
        var offered = Offered(actor, context).ToList();
        if (offered.Where(x => x.State == TalkState.Ready).Select(x => x.Conversation).FirstOrDefault() is { } ready) return new TalkChoice(ready, false, false);
        if (offered.Select(x => x.Conversation).FirstOrDefault() is { } refused) return new TalkChoice(refused, true, false);

        var idle = Owned(actor, ConversationKind.Idle).FirstOrDefault(x => Unlocked(x, context));
        return idle is null ? null : new TalkChoice(idle, false, true);
    }

    /// <summary>Whether the actor has something new to say: a talk Ready or Refused, for the talk menu's marker and balloons.</summary>
    public bool HasNew(Guid actor) => Context() is { } context && Offered(actor, context).Any();

    /// <summary>The talk the board picked has run to its end: with one new talk at a time, that's the actor's new talk until the board refreshes.</summary>
    public void Played(Guid actor, Conversation conversation)
    {
        if (conversation.Repeatable || conversation.Kind == ConversationKind.Idle) return;
        gameStateService.TalkPacing[actor] = Chapter();
    }

    /// <summary>Everyone may offer their next new talk again.</summary>
    public void Refresh() => gameStateService.TalkPacing.Clear();

    /// <summary>A new map has loaded.</summary>
    public void MapChanged()
    {
        if (gameDataService.Relationships.RefreshOnMapChange) Refresh();
    }

    /// <summary>
    /// For testing (the Talk Check panel): every talk the actor owns, best first, with where it stands now and why: the
    /// condition that failed, who isn't in the party, the place, or that it was seen.
    /// </summary>
    public IReadOnlyList<TalkReport> Explain(Guid actor)
    {
        var context = Context();
        var pick = Pick(actor);
        var paced = IsPaced(actor);
        return [.. Owned(actor, null).Select(x => Report(x, context, paced, pick))];
    }

    /// <summary>Whether the actor has had their one new talk and offers nothing new until the board refreshes.</summary>
    public bool HasHadNewTalk(Guid actor) => IsPaced(actor);

    #endregion

    #region Private Methods

    private sealed record Check(MapEntity Player, IReadOnlySet<string> Tags);

    // what every check this time shares: conditions are checked against the player, and the place's tags
    private Check? Context() => gameStateService.Player is { } player ? new Check(player, locationTagService.Current()) : null;

    // the Ready and Refused talks the actor offers now, best first; none while they've had their new talk
    private IEnumerable<(Conversation Conversation, TalkState State)> Offered(Guid actor, Check context)
    {
        if (IsPaced(actor)) return [];
        return Owned(actor, null)
            .Where(x => x.Kind is not (ConversationKind.Idle or ConversationKind.Skit))
            .Select(x => (Conversation: x, State: State(x, context)))
            .Where(x => x.State is TalkState.Ready or TalkState.Refused);
    }

    // the actor's talks (of one kind, or all), best first: highest priority, then the lowest Id
    private IEnumerable<Conversation> Owned(Guid actor, ConversationKind? kind) => gameDataService.Conversations
        .Where(x => x.Owner == actor && (kind is null || x.Kind == kind))
        .OrderByDescending(x => x.Priority)
        .ThenBy(x => x.Id);

    private TalkReport Report(Conversation conversation, Check? context, bool paced, TalkChoice? pick)
    {
        var plays = pick?.Conversation == conversation;
        if (context is null) return new TalkReport(conversation, TalkState.Hidden, "There's no player on the map.", false);

        var state = State(conversation, context);
        var reason = state switch
        {
            TalkState.Expired => gameStateService.SeenConversations.Contains(conversation.Key.Trim()) && conversation.Kind != ConversationKind.Idle
                ? "Seen already, and it isn't repeatable."
                : $"Expired: {conversation.ExpiryConditions.First(x => Passed(x, context))} passed.",
            TalkState.Hidden => HiddenReason(conversation, context),
            TalkState.Refused => $"Refused: needs {conversation.Requirement.First(x => !Passed(x, context))}.",
            _ => "Ready."
        };

        if (conversation.Kind == ConversationKind.Skit) reason += " It's a skit, so the skit system offers it, not the talk board.";
        else if (conversation.Kind == ConversationKind.Idle) reason += " Idle talk: plays when there's nothing new.";
        else if (paced && state is TalkState.Ready or TalkState.Refused) reason += $" Held back: {Name(conversation.Owner)} has had their new talk this chapter (rest to refresh the board).";

        if (plays) reason = (pick!.Refusal ? "Plays next (its refusal). " : "Plays next. ") + reason;
        return new TalkReport(conversation, state, reason, plays);
    }

    // the first thing keeping an unlocked-looking talk hidden, in the order the board checks them
    private string HiddenReason(Conversation conversation, Check context)
    {
        if (conversation.Owner is { } owner && !gameStateService.ActiveParty.Contains(owner)) return $"Hidden: {Name(owner)} isn't in the active party.";
        if (conversation.Participants.FirstOrDefault(x => !gameStateService.ActiveParty.Contains(x)) is var missing && missing != Guid.Empty)
        {
            return $"Hidden: {Name(missing)} isn't in the active party.";
        }

        if (!conversation.Where.Allows(context.Tags))
        {
            var here = context.Tags.Count > 0 ? string.Join(", ", context.Tags) : "no tags";
            return $"Hidden: it happens {conversation.Where}, and here has {here}.";
        }

        if (conversation.Conditions.FirstOrDefault(x => !Passed(x, context)) is { } failed) return $"Hidden: {failed} fails.";
        if (conversation.Requirement.FirstOrDefault(x => !Passed(x, context)) is { } needed) return $"Hidden: needs {needed}, and it has no refusal to play instead.";
        return "Hidden.";
    }

    private string Name(Guid? actor) =>
        actor is not { } id ? "?" :
        gameStateService.Actors.GetValueOrDefault(id)?.Name
        ?? gameDataService.Actors.FirstOrDefault(x => x.Guid == id)?.Name
        ?? "?";

    private TalkState State(Conversation conversation, Check? context)
    {
        if (context is null) return TalkState.Hidden;

        var seen = conversation.Kind != ConversationKind.Idle && !conversation.Repeatable
                   && gameStateService.SeenConversations.Contains(conversation.Key.Trim());
        if (seen || conversation.ExpiryConditions.Any(x => Passed(x, context))) return TalkState.Expired;
        if (!Unlocked(conversation, context)) return TalkState.Hidden;
        if (conversation.Requirement.All(x => Passed(x, context))) return TalkState.Ready;
        return conversation.RefuseActions.Count > 0 ? TalkState.Refused : TalkState.Hidden;
    }

    // its conditions pass, everyone in it (the owner too) is in the active party, and the place suits it
    private bool Unlocked(Conversation conversation, Check context) =>
        (conversation.Owner is not { } owner || gameStateService.ActiveParty.Contains(owner))
        && conversation.Participants.All(gameStateService.ActiveParty.Contains)
        && conversation.Where.Allows(context.Tags)
        && conversation.Conditions.All(x => Passed(x, context));

    private bool Passed(Condition condition, Check context) => conditionService.Passed(condition, context.Player);

    // had their new talk in this chapter, with one new talk at a time on
    private bool IsPaced(Guid actor) =>
        gameDataService.Relationships.OneNewTalkAtATime
        && gameStateService.TalkPacing.TryGetValue(actor, out var chapter)
        && string.Equals(chapter, Chapter(), StringComparison.OrdinalIgnoreCase);

    private string Chapter() => gameDataService.Relationships.ChapterVariable is { Length: > 0 } name
        ? gameStateService.Variables.GetValueOrDefault(name, string.Empty)
        : string.Empty;

    #endregion
}
