namespace GameLibrary.Enumerations;

/// <summary>
/// What a conversation is for (DialogueSystem.md 3.1). Used for sorting and the editor's filters, except Skit, which the
/// skit system plays instead of the talk board.
/// </summary>
public enum ConversationKind
{
    Story,
    Quest,
    Influence,
    Skit,
    Scene,
    Idle
}
