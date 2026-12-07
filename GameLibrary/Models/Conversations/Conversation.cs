using System.Collections.ObjectModel;
using System.Text.Json.Serialization;
using GameLibrary.Enumerations;
using GameLibrary.Models.Actions;
using GameLibrary.Models.Conditions;
using GameLibrary.Models.Locations;
using GameLibrary.Services.Json;

namespace GameLibrary.Models.Conversations;

/// <summary>
/// A talk (DialogueSystem.md 3.1): its settings and a list of the same PageActions a map page runs, so a talk can do
/// anything an event can. Kept in its own database (Conversations\&lt;guid&gt;.data) rather than on map events, so a game
/// can have hundreds. Played by Key from a Play Conversation action, and by the talk board (section 6) when its Owner
/// is talked to: a talk that has expired is gone, one whose Conditions, people or place don't match is hidden, and one
/// that passes those but not its Requirement plays its refusal instead (or stays hidden when it has none). A Skit
/// (section 11) is offered by the skit system instead: a prompt in a corner, or played by itself when Mandatory.
/// </summary>
public partial class Conversation : BaseModel
{
    #region Properties

    // the readable id scripts, flags and Play Conversation use, such as rusk_05_pits
    public string Key
    {
        get;
        set => SetField(ref field, value);
    } = string.Empty;

    // shown in the talk log
    public string Title
    {
        get;
        set => SetField(ref field, value);
    } = string.Empty;

    public ConversationKind Kind
    {
        get;
        set => SetField(ref field, value);
    }

    // the character this talk belongs to, for the talk board; empty for a scene
    public Guid? Owner
    {
        get;
        set => SetField(ref field, value);
    }

    // everyone who must be in the active party, the owner included
    public ObservableCollection<Guid> Participants { get; init; } = [];

    // all must pass for the talk to be available ("when:"), and for Play Conversation's first match
    public ObservableCollection<Condition> Conditions { get; init; } = [];

    // if any passes the talk is gone for good ("until:"), checked before everything else
    public ObservableCollection<Condition> ExpiryConditions { get; init; } = [];

    // the places it can happen: anywhere unless it says otherwise
    public LocationRule Where { get; init; } = new();

    // the influence gate ("needs:"): unlocked but failing this, the character refuses instead of talking
    public ObservableCollection<Condition> Requirement { get; init; } = [];

    // what plays when the character refuses ("refuse:"); empty keeps a talk that fails its Requirement hidden
    [JsonConverter(typeof(PageActionListConverter))]
    public ObservableCollection<PageAction> RefuseActions { get; init; } = [];

    // higher plays first when one character has several talks ready
    public int Priority
    {
        get;
        set => SetField(ref field, value);
    }

    // a seen talk doesn't come back unless this is on
    public bool Repeatable
    {
        get;
        set => SetField(ref field, value);
    }

    // the talk itself
    [JsonConverter(typeof(PageActionListConverter))]
    public ObservableCollection<PageAction> Actions { get; init; } = [];

    #endregion

    #region Skit

    // a skit (Kind Skit, DialogueSystem.md 11) that plays by itself at the first safe moment, with no prompt
    public bool Mandatory
    {
        get;
        set => SetField(ref field, value);
    }

    // the text on the prompt and the skit's opening banner; empty uses the Title
    public string PromptTitle
    {
        get;
        set => SetField(ref field, value ?? string.Empty);
    } = string.Empty;

    // seconds the prompt stays before it goes away until the next chance; 0 uses the game's setting
    public int Waits
    {
        get;
        set => SetField(ref field, value);
    }

    // the busts stand in the order of Participants (the owner first when it isn't listed) instead of the order
    // people first speak in, for a skit that wants two characters on opposite sides
    public bool FixedOrder
    {
        get;
        set => SetField(ref field, value);
    }

    #endregion

    #region Overrides

    public override string ToString() => string.IsNullOrWhiteSpace(Title) ? Key : $"{Key} ({Title})";

    #endregion
}
