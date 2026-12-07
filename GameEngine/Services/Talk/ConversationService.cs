using GameEngine.Pages;
using GameEngine.Services.GameState;
using GameLibrary.Models.Conversations;
using GameLibrary.Services.GameData;

namespace GameEngine.Services.Talk;

/// <summary>
/// Plays conversations (DialogueSystem.md 5): a talk's actions run as a list of their own on top of the page that
/// played it, and the page carries on once the talk is done. A talk that runs to its end is marked seen (its Key goes
/// into SeenConversations and the talk log); one cut short (Exit Page Actions, the game closed) isn't. A refusal is
/// never marked seen. Keys are matched ignoring capitals.
/// </summary>
public class ConversationService(IGameDataService gameDataService, IGameStateService gameStateService)
{
    #region Methods

    public Conversation? Find(string? key) => string.IsNullOrWhiteSpace(key)
        ? null
        : gameDataService.Conversations.FirstOrDefault(x => string.Equals(x.Key, key.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>Plays the talk; finished is called after it's marked seen, when it has run to its end.</summary>
    public void Play(PageRun run, Conversation conversation, Action? finished = null) =>
        run.Lists.Push(new ActionList(conversation.Actions, () =>
        {
            MarkSeen(conversation);
            finished?.Invoke();
        }));

    public void PlayRefusal(PageRun run, Conversation conversation) => run.Lists.Push(new ActionList(conversation.RefuseActions));

    #endregion

    #region Private Methods

    private void MarkSeen(Conversation conversation)
    {
        var key = conversation.Key.Trim();
        if (key.Length == 0 || !gameStateService.SeenConversations.Add(key)) return;
        gameStateService.TalkLog.Add(key);
    }

    #endregion
}
