using GameLibrary.Commands;
using GameLibrary.Models.Conversations;
using MercuryLibrary.WinUI3Components;

namespace GameMaker.UX.Models.Choices;

/// <summary>
/// One row of a Play Conversation's First Matching list: the conversation picked by its Key, and a button to take the
/// row out. The list is tried top to bottom, so the order matters.
/// </summary>
public class ConversationPick(
    IReadOnlyList<Conversation> conversations,
    string? key,
    Action changed,
    Action<ConversationPick> remove) : PropertyChangedUpdater
{
    #region Properties

    public IReadOnlyList<Conversation> Conversations => conversations;

    public string? Key
    {
        get;
        set
        {
            if (SetField(ref field, value)) changed();
        }
    } = key;

    #endregion

    #region Commands

    public RelayCommand RemoveCommand => field ??= new RelayCommand(() => remove(this));

    #endregion
}
