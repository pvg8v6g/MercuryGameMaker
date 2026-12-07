using GameLibrary.Enumerations;
using GameLibrary.Models.Media;
using MercuryLibrary.WinUI3Components;

namespace GameLibrary.Models.GameData;

/// <summary>
/// The sounds of one battle transition (GameSettings.TransitionSounds), so every troop that uses it sounds the same.
/// Sound plays the moment the transition starts. A transition with a second beat (Shatter's break, Slash's split) can
/// also stop on that beat for Pause milliseconds, the cracked screen or the cut held still, and play SecondSound as it
/// carries on.
/// </summary>
public partial class BattleTransitionSounds : PropertyChangedUpdater
{
    #region Properties

    public BattleTransition Transition
    {
        get;
        set => SetField(ref field, value);
    }

    // plays as the transition starts (Shatter's crack, Slash's cut), none for silent
    public AudioFile? Sound
    {
        get;
        set => SetField(ref field, value);
    }

    // plays on the second beat, after the pause (Shatter's break, Slash's split), none for silent
    public AudioFile? SecondSound
    {
        get;
        set => SetField(ref field, value);
    }

    // how long the transition holds still on its second beat, in milliseconds
    public int Pause
    {
        get;
        set => SetField(ref field, Math.Clamp(value, 0, 5000));
    }

    #endregion

    #region Public Methods

    // how far through the transition (0 to 1) its second beat is, null for one that runs in a single movement. These
    // match where ScreenTransition's drawing changes step: Shatter's cracks are all out at 0.3, Slash's cut is across
    // the screen at 0.25
    public static float? BeatOf(BattleTransition transition) => transition switch
    {
        BattleTransition.Shatter => 0.3f,
        BattleTransition.Slash => 0.25f,
        _ => null
    };

    // what the two sounds are called for a transition
    public static string FirstNameOf(BattleTransition transition) => transition switch
    {
        BattleTransition.Shatter => "Crack Sound",
        BattleTransition.Slash => "Cut Sound",
        _ => "Sound"
    };

    public static string SecondNameOf(BattleTransition transition) => transition switch
    {
        BattleTransition.Shatter => "Break Sound",
        BattleTransition.Slash => "Split Sound",
        _ => "Second Sound"
    };

    #endregion
}
