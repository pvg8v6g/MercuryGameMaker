using GameEngine.Services.Conditions;
using GameEngine.Services.GameState;
using GameEngine.Services.Talk;
using GameLibrary.Models.Actions;
using GameLibrary.Models.Conversations;

namespace GameEngine.Pages.Handlers;

/// <summary>
/// Play Conversation (DialogueSystem.md 3.2): runs a conversation's actions as a list of their own on top of the
/// page's, and the page carries on after it once the talk is done. One conversation by Key plays whatever its
/// conditions say; First Matching plays the first of its list whose conditions pass and whose people are all in the
/// active party, and nothing when none do. A Key that matches no conversation plays nothing. A conversation that runs
/// to its end is marked seen (its Key goes into SeenConversations and the talk log).
/// </summary>
public class PlayConversationHandler(
    IGameStateService gameStateService,
    IConditionService conditionService,
    ConversationService conversationService) : ActionHandler<PlayConversationAction>
{
    protected override ActionResult Start(PageRun run, PlayConversationAction action)
    {
        var conversation = action.FirstMatching
            ? action.Keys.Select(conversationService.Find).FirstOrDefault(x => x is not null && Matches(x, run))
            : conversationService.Find(action.Key);

        if (conversation is not null) conversationService.Play(run, conversation);
        return ActionResult.Done;
    }

    private bool Matches(Conversation conversation, PageRun run) =>
        conversation.Participants.All(gameStateService.ActiveParty.Contains)
        && conversation.Conditions.All(x => conditionService.Passed(x, run.Entity));
}
