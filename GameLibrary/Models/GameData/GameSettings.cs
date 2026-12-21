using GameLibrary.Enumerations;
using GameLibrary.Models.Media;
using GameLibrary.Models.TimeOfDay;
using MercuryLibrary.WinUI3Components;

namespace GameLibrary.Models.GameData;

/// <summary>
/// Rules that apply to the whole game, set per game in the editor.
/// Saved on its own in Settings\GameSettings.data.
/// </summary>
public partial class GameSettings : PropertyChangedUpdater
{
    #region Constants

    public const int DefaultLevelCap = 99;

    #endregion

    #region Properties

    // the highest level an actor can reach, growths are made for levels 1 to this
    public int LevelCap
    {
        get;
        set => SetField(ref field, Math.Max(1, value));
    } = DefaultLevelCap;

    // total experience to reach a level is ExperienceBase * (level - 1) ^ ExperienceExponent: with 20 and 2, level 2 takes 20
    // and level 10 takes 1620. Experience is a running total on the actor, it isn't spent on levelling
    public int ExperienceBase
    {
        get;
        set => SetField(ref field, Math.Max(1, value));
    } = 20;

    public double ExperienceExponent
    {
        get;
        set => SetField(ref field, Math.Max(1, value));
    } = 2;

    public int ExperienceForLevel(int level) => level <= 1 ? 0 : (int) Math.Round(ExperienceBase * Math.Pow(level - 1, ExperienceExponent));

    // the volume and pitch a new sound starts with (a sound effect, music track or the like that nothing was set on). The
    // sounds already in the game keep their own. Copied to AudioDefaults, which the models read
    public double DefaultVolume
    {
        get;
        set
        {
            SetField(ref field, Math.Clamp(value, 0.0, 1.0));
            AudioDefaults.Volume = field;
        }
    } = AudioDefaults.StandardVolume;

    public double DefaultPitch
    {
        get;
        set
        {
            SetField(ref field, Math.Clamp(value, 0.1, 4.0));
            AudioDefaults.Pitch = field;
        }
    } = AudioDefaults.StandardPitch;

    // the short sound effect (a file in Media\SFX) played when the victory screen opens, none when there isn't one. The screen
    // goes away when it's over
    public AudioFile? VictorySfx
    {
        get;
        set => SetField(ref field, value);
    }

    // the animation (Animations page) every fighter plays over and over while it casts an arte, stopping when the cast
    // ends or is broken: the generic one, for an arte with no element that has its own (an element's CastAnimation) and
    // no cast animation of its own (Arte.CastAnimation). None plays nothing
    public Guid? CastAnimation
    {
        get;
        set => SetField(ref field, value);
    }

    // the animation (Animations page) played in the middle of the screen once a won battle's pickup time is over, a banner
    // such as VICTORY. The victory screen opens the moment it finishes. None plays nothing
    public Guid? VictoryAnimation
    {
        get;
        set => SetField(ref field, value);
    }

    // the animation played in the middle of the screen the moment the party falls in a battle that can end the game (not
    // one marked Can Lose). The Game Over screen waits for it to finish. None plays nothing
    public Guid? DefeatAnimation
    {
        get;
        set => SetField(ref field, value);
    }

    // what losing a battle does once the Game Over screen is closed: the game is over, or the battle is fought again
    public DefeatOutcome Defeat
    {
        get;
        set => SetField(ref field, value);
    } = DefeatOutcome.GameOver;

    // the short sound effect (a file in Media\SFX) played when the Game Over screen opens, none when there isn't one
    public AudioFile? DefeatSfx
    {
        get;
        set => SetField(ref field, value);
    }

    // how the screen goes when a battle starts, unless the troop has its own
    public BattleTransition BattleTransition
    {
        get;
        set => SetField(ref field, value);
    } = BattleTransition.Shatter;

    // how many updates the battle transition takes (60 is a second)
    public int BattleTransitionLength
    {
        get;
        set => SetField(ref field, Math.Clamp(value, 10, 300));
    } = 60;

    // each transition's sounds (and pause on its second beat), at most one entry a transition. One with no entry is silent
    public List<BattleTransitionSounds> TransitionSounds
    {
        get;
        set => SetField(ref field, value ?? []);
    } = [];

    public BattleTransitionSounds? SoundsOf(BattleTransition transition) => TransitionSounds.FirstOrDefault(x => x.Transition == transition);

    // the transition turns red when the party is caught from behind
    public bool AmbushTint
    {
        get;
        set => SetField(ref field, value);
    } = true;

    // the icons shown for Life and Mana, which aren't attributes with icons of their own (set on the Terms page)
    public GameIcon LifeIcon
    {
        get;
        set => SetField(ref field, value ?? GameIcon.None);
    } = GameIcon.None;

    public GameIcon ManaIcon
    {
        get;
        set => SetField(ref field, value ?? GameIcon.None);
    } = GameIcon.None;

    // the icon for money, shown on money an enemy drops
    public GameIcon MoneyIcon
    {
        get;
        set => SetField(ref field, value ?? GameIcon.None);
    } = GameIcon.None;

    // the game's name on the title screen; empty uses the game folder's name
    public string GameTitle
    {
        get;
        set => SetField(ref field, value ?? string.Empty);
    } = string.Empty;

    // map art with heights: how many map rows one level of height lifts a surface up the picture. It comes from the camera
    // the art was rendered with (Cordova's terrain: 185)
    public double RowsPerLevel
    {
        get;
        set => SetField(ref field, Math.Max(1, value));
    } = 185;

    // how many save slots the player has, at least 1
    public int SaveSlots
    {
        get;
        set => SetField(ref field, Math.Clamp(value, 1, 99));
    } = 3;

    // what the game calls Life, Mana and money, so a game can say HP, MP or Magic, and Gold or Crowns
    public string LifeName
    {
        get;
        set => SetField(ref field, string.IsNullOrWhiteSpace(value) ? "Life" : value);
    } = "Life";

    public string ManaName
    {
        get;
        set => SetField(ref field, string.IsNullOrWhiteSpace(value) ? "Mana" : value);
    } = "Mana";

    public string MoneyName
    {
        get;
        set => SetField(ref field, string.IsNullOrWhiteSpace(value) ? "Money" : value);
    } = "Money";

    // dialogue: the letters typed a second, 0 shows every box at once
    public int TextSpeed
    {
        get;
        set => SetField(ref field, Math.Max(0, value));
    } = 45;

    // dialogue: the colour of ==highlighted== words and of the speaker's name
    public string HighlightColor
    {
        get;
        set => SetField(ref field, string.IsNullOrWhiteSpace(value) ? "#F2D58A" : value);
    } = "#F2D58A";

    // dialogue: the colours {color:name} can use, by name, so a game keeps one palette
    public Dictionary<string, string> TextColors
    {
        get;
        set => SetField(ref field, value ?? []);
    } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["gold"] = "#F2D58A",
        ["red"] = "#E0605A",
        ["green"] = "#7CCB7A",
        ["blue"] = "#6FA8E8",
        ["purple"] = "#B48AE0",
        ["orange"] = "#E89A50",
        ["grey"] = "#9A9488",
        ["white"] = "#FFFFFF"
    };

    // dialogue: the sounds (files in Media\SFX) for moving the cursor in a question and for picking, none for silent
    public AudioFile? CursorSfx
    {
        get;
        set => SetField(ref field, value);
    }

    public AudioFile? ConfirmSfx
    {
        get;
        set => SetField(ref field, value);
    }

    // day and night: off until a game turns it on (System page)
    public TimeOfDaySettings TimeOfDay
    {
        get;
        set => SetField(ref field, value);
    } = new();

    // character shadows: under the feet, from the sun and moon, and from lights (System page)
    public ShadowSettings Shadows
    {
        get;
        set => SetField(ref field, value);
    } = new();

    #endregion
}
