using System.Collections.ObjectModel;
using MercuryLibrary.WinUI3Components;

namespace GameLibrary.Models.Relationships;

/// <summary>
/// Influence (DialogueSystem.md 3.5), kept in Settings\Relationships.data: how each character feels about the player, a
/// number that choices and story events move. An optional module: with it off, or no actor in it, influence never shows.
/// </summary>
public partial class RelationshipSettings : PropertyChangedUpdater
{
    #region Properties

    public bool Enabled
    {
        get;
        set => SetField(ref field, value);
    } = true;

    // "Rusk approves." in a corner when influence changes
    public bool ShowNotes
    {
        get;
        set => SetField(ref field, value);
    } = true;

    // {name} is the actor's name
    public string ApproveText
    {
        get;
        set => SetField(ref field, string.IsNullOrWhiteSpace(value) ? DefaultApprove : value);
    } = DefaultApprove;

    public string DisapproveText
    {
        get;
        set => SetField(ref field, string.IsNullOrWhiteSpace(value) ? DefaultDisapprove : value);
    } = DefaultDisapprove;

    // the change's number on the note too (+3), for testing; players normally never see the numbers
    public bool ShowNumbers
    {
        get;
        set => SetField(ref field, value);
    }

    public ObservableCollection<RelationshipEntry> Entries { get; init; } = [];

    #endregion

    #region Talk board

    // the talk board and its menu (DialogueSystem.md 6) work with influence on or off: they're on while any
    // conversation has an owner. These settings shape them

    // each character offers one new talk, then nothing new until the board is refreshed (resting, the chapter moving
    // on, a Refresh Talk Board action), so a player who ignored someone isn't handed a backlog
    public bool OneNewTalkAtATime
    {
        get;
        set => SetField(ref field, value);
    } = true;

    // the variable that counts the story along (chapter): when its value changes, the board refreshes
    public string ChapterVariable
    {
        get;
        set => SetField(ref field, value ?? string.Empty);
    } = "chapter";

    // going to another map refreshes the board too
    public bool RefreshOnMapChange
    {
        get;
        set => SetField(ref field, value);
    }

    // where this location tag is on, the talk menu won't open and nobody shows a talk balloon (cutscenes, boss rooms)
    public string NoTalkTag
    {
        get;
        set => SetField(ref field, string.IsNullOrWhiteSpace(value) ? DefaultNoTalkTag : value.Trim());
    } = DefaultNoTalkTag;

    // the balloon shown over a party member standing on the map (at camp) while they have something new to say
    public Guid? TalkBalloonId
    {
        get;
        set => SetField(ref field, value);
    }

    // seconds between one talk balloon finishing and the next over the same person
    public int TalkBalloonSeconds
    {
        get;
        set => SetField(ref field, Math.Max(0, value));
    } = 6;

    #endregion

    #region Constants

    public const string DefaultNoTalkTag = "no_talk";


    public const string DefaultApprove = "{name} approves.";

    public const string DefaultDisapprove = "{name} disapproves.";

    #endregion

    #region Methods

    public RelationshipEntry? For(Guid actor) => Enabled ? Entries.FirstOrDefault(x => x.Actor == actor) : null;

    #endregion
}

/// <summary>One actor's influence: its range, where it starts, its tiers, and what happens if it ever hits bottom.</summary>
public partial class RelationshipEntry : PropertyChangedUpdater
{
    #region Properties

    public Guid Actor
    {
        get;
        set => SetField(ref field, value);
    }

    public int Min
    {
        get;
        set => SetField(ref field, value);
    }

    public int Max
    {
        get;
        set => SetField(ref field, value);
    } = 100;

    public int Start
    {
        get;
        set => SetField(ref field, value);
    } = 50;

    // in order from the bottom: a value belongs to the highest tier whose From it reaches
    public ObservableCollection<RelationshipTier> Tiers { get; init; } = [];

    // influence reaching BurnAt sets BurnSwitch for good, even if it recovers (a burned bridge)
    public bool Burns
    {
        get;
        set => SetField(ref field, value);
    }

    public int BurnAt
    {
        get;
        set => SetField(ref field, value);
    }

    public string BurnSwitch
    {
        get;
        set => SetField(ref field, value ?? string.Empty);
    } = string.Empty;

    // other tier names, used while their switch is on (Garrick after the betrayal); the first whose switch is on wins
    public ObservableCollection<RelationshipTierSet> TierSets { get; init; } = [];

    #endregion

    #region Methods

    public int Clamp(int value) => Math.Clamp(value, Math.Min(Min, Max), Math.Max(Min, Max));

    /// <summary>The tiers in use while these switches are on: the first tier set whose switch is on, else the normal tiers.</summary>
    public IReadOnlyList<RelationshipTier> TiersFor(Func<string, bool> isOn) =>
        TierSets.FirstOrDefault(x => x.Switch.Length > 0 && isOn(x.Switch) && x.Tiers.Count > 0)?.Tiers ?? Tiers;

    /// <summary>The tier a value is in, counting from 1 at the bottom, or 0 when there are no tiers.</summary>
    public static int TierIndex(IReadOnlyList<RelationshipTier> tiers, int value)
    {
        var ordered = tiers.OrderBy(x => x.From).ToList();
        var index = 0;
        for (var i = 0; i < ordered.Count; i++)
        {
            if (value >= ordered[i].From) index = i + 1;
        }

        return ordered.Count == 0 ? 0 : Math.Max(1, index);
    }

    /// <summary>The tier's name for a value, or empty when there are no tiers.</summary>
    public static string TierName(IReadOnlyList<RelationshipTier> tiers, int value)
    {
        var index = TierIndex(tiers, value);
        return index == 0 ? string.Empty : tiers.OrderBy(x => x.From).ElementAt(index - 1).Name;
    }

    #endregion
}

/// <summary>A tier: its name and the value it starts at.</summary>
public partial class RelationshipTier : PropertyChangedUpdater
{
    public string Name
    {
        get;
        set => SetField(ref field, value ?? string.Empty);
    } = string.Empty;

    public int From
    {
        get;
        set => SetField(ref field, value);
    }
}

/// <summary>Tier names used instead of the normal ones while a switch is on.</summary>
public partial class RelationshipTierSet : PropertyChangedUpdater
{
    public string Switch
    {
        get;
        set => SetField(ref field, value ?? string.Empty);
    } = string.Empty;

    public ObservableCollection<RelationshipTier> Tiers { get; init; } = [];
}
