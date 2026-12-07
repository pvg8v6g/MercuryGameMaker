using System.Collections.ObjectModel;
using GameLibrary.Commands;
using GameLibrary.Enumerations;
using GameLibrary.Models.GameData;
using GameLibrary.Models.Media;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Media;
using GameLibrary.Utilities;
using GameLibrary.Utilities.Collections;
using GameMaker.UX.Models.TermsPage;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace GameMaker.UX.ViewModels.TermsPage;

/// <summary>
/// The words and icons the game uses for Life, Mana and money, the banners and sound effects that end a battle, and
/// what a lost battle leads to (Settings\GameSettings.data), so a game can call them HP and MP, Magic, Gold and so on.
/// Each card says in plain words what the player will see: the names as the menus show them, and what happens, step by
/// step, when a battle is won or lost. The Dialogue card holds how fast text types, its colours and the question sounds.
/// </summary>
public class TermsPageViewModel(IGameDataService gameDataService, IMediaService mediaService, IAudioService audioService) : BaseViewModel
{
    #region Constants

    private const string None = "(None)";

    // a full dialogue box holds about this many letters, for saying how long one takes to type
    private const int LettersInABox = 200;

    #endregion

    #region Fields

    private GameSettings? _watched;
    private GameSettings? _soundsFor;

    #endregion

    #region Properties

    // the settings are replaced when a game loads, so the page reads them fresh each time it opens
    public GameSettings Settings => gameDataService.GameSettings;

    // the animations the Victory and Defeat banners are chosen from
    public IGameDataService GameDataService => gameDataService;

    // the files in Media\SFX
    public string[] SfxFiles
    {
        get;
        private set => SetField(ref field, value);
    } = [None];

    public string? SelectedVictorySfx
    {
        get => NameOf(Settings.VictorySfx);
        set
        {
            // the combo box pushes null while its items are swapped, which would wipe the choice
            if (value is null || value == SelectedVictorySfx) return;

            Settings.VictorySfx = Choose(Settings.VictorySfx, value);
            RefreshVictorySfx();
            RefreshStories();
        }
    }

    public bool IsVictorySfxSelected => Settings.VictorySfx is not null;

    public double VictorySfxVolume
    {
        get => Settings.VictorySfx?.Volume ?? AudioDefaults.Volume;
        set
        {
            if (Settings.VictorySfx is null || double.IsNaN(value)) return;

            Settings.VictorySfx.Volume = value;
            OnPropertyChanged();
        }
    }

    public double VictorySfxPitch
    {
        get => Settings.VictorySfx?.Pitch ?? AudioDefaults.Pitch;
        set
        {
            if (Settings.VictorySfx is null || double.IsNaN(value)) return;

            Settings.VictorySfx.Pitch = value;
            OnPropertyChanged();
        }
    }

    public string? SelectedDefeatSfx
    {
        get => NameOf(Settings.DefeatSfx);
        set
        {
            if (value is null || value == SelectedDefeatSfx) return;

            Settings.DefeatSfx = Choose(Settings.DefeatSfx, value);
            RefreshDefeatSfx();
            RefreshStories();
        }
    }

    public bool IsDefeatSfxSelected => Settings.DefeatSfx is not null;

    public double DefeatSfxVolume
    {
        get => Settings.DefeatSfx?.Volume ?? AudioDefaults.Volume;
        set
        {
            if (Settings.DefeatSfx is null || double.IsNaN(value)) return;

            Settings.DefeatSfx.Volume = value;
            OnPropertyChanged();
        }
    }

    public double DefeatSfxPitch
    {
        get => Settings.DefeatSfx?.Pitch ?? AudioDefaults.Pitch;
        set
        {
            if (Settings.DefeatSfx is null || double.IsNaN(value)) return;

            Settings.DefeatSfx.Pitch = value;
            OnPropertyChanged();
        }
    }

    // what losing a battle leads to, an enum the page lists itself
    public DefeatOutcome Defeat
    {
        get => Settings.Defeat;
        set
        {
            if (Settings.Defeat == value) return;

            Settings.Defeat = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsGameOver));
            OnPropertyChanged(nameof(IsRetry));
            RefreshStories();
        }
    }

    // the two defeat choices as radio buttons
    public bool IsGameOver
    {
        get => Defeat == DefeatOutcome.GameOver;
        set
        {
            if (value) Defeat = DefeatOutcome.GameOver;
        }
    }

    public bool IsRetry
    {
        get => Defeat == DefeatOutcome.Retry;
        set
        {
            if (value) Defeat = DefeatOutcome.Retry;
        }
    }

    // how the screen goes when a battle starts, the troops that don't pick their own use it
    public BattleTransition BattleTransition
    {
        get => Settings.BattleTransition;
        set
        {
            if (Settings.BattleTransition == value) return;

            Settings.BattleTransition = value;
            OnPropertyChanged();
            RefreshStories();
        }
    }

    // the number box works in doubles, the setting in whole slots
    public double SaveSlots
    {
        get => Settings.SaveSlots;
        set
        {
            if (double.IsNaN(value) || (int) Math.Round(value) == Settings.SaveSlots) return;
            Settings.SaveSlots = (int) Math.Round(value);
            OnPropertyChanged();
        }
    }

    // the transition's length, shown in milliseconds like every other time and kept in updates
    public double BattleTransitionMilliseconds
    {
        get => Math.Round(Settings.BattleTransitionLength * gameDataService.FrameRate);
        set
        {
            if (double.IsNaN(value) || gameDataService.FrameRate <= 0) return;

            var updates = (int) Math.Round(value / gameDataService.FrameRate);
            if (updates == Settings.BattleTransitionLength) return;

            Settings.BattleTransitionLength = updates;
            OnPropertyChanged();
            RefreshStories();
        }
    }

    // what the player sees when a battle starts
    public string BattleStartStory
    {
        get;
        private set => SetField(ref field, value);
    } = string.Empty;

    // the names the way the menus show them
    public string NamesPreview
    {
        get;
        private set => SetField(ref field, value);
    } = string.Empty;

    // dialogue: letters a second, 0 shows each box at once
    public int TextSpeed
    {
        get => Settings.TextSpeed;
        set
        {
            if (value == Settings.TextSpeed) return;

            Settings.TextSpeed = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsInstantText));
            OnPropertyChanged(nameof(IsTypedText));
            RefreshStories();
        }
    }

    public bool IsInstantText
    {
        get => Settings.TextSpeed <= 0;
        set
        {
            if (value == IsInstantText) return;
            TextSpeed = value ? 0 : 45;
        }
    }

    public bool IsTypedText => !IsInstantText;

    // the colour of ==highlighted== words and of the speaker's name
    public Color HighlightColor
    {
        get => Settings.HighlightColor.ToColorOr(GameLibrary.Dialogue.DialoguePalette.DefaultHighlight);
        set
        {
            if (Settings.HighlightColor == value.ToHex()) return;

            Settings.HighlightColor = value.ToHex();
            OnPropertyChanged();
            OnPropertyChanged(nameof(HighlightBrush));
            OnPropertyChanged(nameof(HighlightHex));
        }
    }

    public SolidColorBrush HighlightBrush => new(HighlightColor);

    public string HighlightHex => HighlightColor.ToHex();

    // the colours {color:name} can use
    public ObservableCollection<TextColorRow> TextColors { get; } = [];

    // every transition's sounds, and the pause on its second beat
    public ObservableCollection<TransitionSoundRow> TransitionSounds { get; } = [];

    public string? SelectedCursorSfx
    {
        get => NameOf(Settings.CursorSfx);
        set
        {
            if (value is null || value == SelectedCursorSfx) return;

            Settings.CursorSfx = Choose(Settings.CursorSfx, value);
            OnPropertyChanged();
            PlayCursorSfxCommand.RaiseCanExecuteChanged();
        }
    }

    public string? SelectedConfirmSfx
    {
        get => NameOf(Settings.ConfirmSfx);
        set
        {
            if (value is null || value == SelectedConfirmSfx) return;

            Settings.ConfirmSfx = Choose(Settings.ConfirmSfx, value);
            OnPropertyChanged();
            PlayConfirmSfxCommand.RaiseCanExecuteChanged();
        }
    }

    // how long a box takes to type, in words
    public string TextStory
    {
        get;
        private set => SetField(ref field, value);
    } = string.Empty;

    // what happens, step by step, when a battle is won
    public string VictoryStory
    {
        get;
        private set => SetField(ref field, value);
    } = string.Empty;

    // and when it's lost
    public string DefeatStory
    {
        get;
        private set => SetField(ref field, value);
    } = string.Empty;

    #endregion

    #region Commands

    public RelayCommand PlayVictorySfxCommand => field ??= new RelayCommand(() => Play(Settings.VictorySfx), () => IsVictorySfxSelected);

    public RelayCommand PlayDefeatSfxCommand => field ??= new RelayCommand(() => Play(Settings.DefeatSfx), () => IsDefeatSfxSelected);

    // one stop does for both
    public RelayCommand StopSfxCommand => field ??= new RelayCommand(audioService.StopSfx);

    public RelayCommand PlayCursorSfxCommand => field ??= new RelayCommand(() => Play(Settings.CursorSfx), () => Settings.CursorSfx is not null);

    public RelayCommand PlayConfirmSfxCommand => field ??= new RelayCommand(() => Play(Settings.ConfirmSfx), () => Settings.ConfirmSfx is not null);

    public RelayCommand AddTextColorCommand => field ??= new RelayCommand(AddTextColor);

    #endregion

    #region Actions

    protected override Task LoadedAction()
    {
        SfxFiles = [None, .. mediaService.GetMediaFiles(Cache.Sfx)];

        // a newly loaded game brings new settings
        if (!ReferenceEquals(_watched, Settings))
        {
            if (_watched is not null) _watched.PropertyChanged -= OnSettingsChanged;
            _watched = Settings;
            _watched.PropertyChanged += OnSettingsChanged;
        }

        OnPropertyChanged(nameof(Settings));
        OnPropertyChanged(nameof(Defeat));
        OnPropertyChanged(nameof(IsGameOver));
        OnPropertyChanged(nameof(IsRetry));
        OnPropertyChanged(nameof(BattleTransition));
        OnPropertyChanged(nameof(BattleTransitionMilliseconds));
        OnPropertyChanged(nameof(SaveSlots));
        OnPropertyChanged(nameof(TextSpeed));
        OnPropertyChanged(nameof(IsInstantText));
        OnPropertyChanged(nameof(IsTypedText));
        OnPropertyChanged(nameof(HighlightColor));
        OnPropertyChanged(nameof(HighlightBrush));
        OnPropertyChanged(nameof(HighlightHex));
        OnPropertyChanged(nameof(SelectedCursorSfx));
        OnPropertyChanged(nameof(SelectedConfirmSfx));
        PlayCursorSfxCommand.RaiseCanExecuteChanged();
        PlayConfirmSfxCommand.RaiseCanExecuteChanged();
        RefreshTextColors();
        RefreshTransitionSounds();
        RefreshStories();
        RefreshVictorySfx();
        RefreshDefeatSfx();
        return Task.CompletedTask;
    }

    // a new colour with a name that isn't taken yet
    private void AddTextColor()
    {
        var number = 1;
        while (TextColors.Any(x => string.Equals(x.Name.Trim(), $"color{number}", StringComparison.OrdinalIgnoreCase))) number++;

        TextColors.Add(new TextColorRow($"color{number}", "#FFFFFF", SaveTextColors, RemoveTextColor));
        SaveTextColors();
    }

    private void RemoveTextColor(TextColorRow row)
    {
        TextColors.Remove(row);
        SaveTextColors();
    }

    // the settings are rebuilt from the rows; a row with no name is skipped, and of two with one name the first wins
    private void SaveTextColors()
    {
        Dictionary<string, string> colors = new(StringComparer.OrdinalIgnoreCase);
        foreach (var row in TextColors)
        {
            var name = row.Name.Trim();
            if (name.Length > 0) colors.TryAdd(name, row.Hex);
        }

        Settings.TextColors = colors;
    }

    private void RefreshTextColors()
    {
        TextColors.Clear();
        foreach (var (name, hex) in Settings.TextColors) TextColors.Add(new TextColorRow(name, hex, SaveTextColors, RemoveTextColor));
    }

    // one row a transition, rebuilt when a newly loaded game brings new settings
    private void RefreshTransitionSounds()
    {
        if (TransitionSounds.Count > 0 && ReferenceEquals(_soundsFor, Settings))
        {
            foreach (var row in TransitionSounds) row.RefreshFiles();
            return;
        }

        _soundsFor = Settings;
        TransitionSounds.Clear();
        foreach (var transition in Enum.GetValues<BattleTransition>())
        {
            TransitionSounds.Add(new TransitionSoundRow(transition, Settings, () => SfxFiles, Play, RefreshStories));
        }
    }

    #endregion

    #region Private Methods

    private void OnSettingsChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => RefreshStories();

    private void RefreshStories()
    {
        TextStory = Settings.TextSpeed <= 0
            ? "Each dialogue box shows all at once. Holding Shift moves through the boxes quickly."
            : $"Text types out at {Settings.TextSpeed} letters a second, so a full box takes about {LettersInABox / (double) Settings.TextSpeed:0.#} seconds. " +
              "Enter shows the rest of a box at once, and holding Shift races through. {slow} and {fast} in a line change the speed for a few words.";

        NamesPreview = $"In the menus: 120 / 120 {Settings.LifeName}, 30 / 30 {Settings.ManaName}, and 500 {Settings.MoneyName}.";

        var victoryBanner = gameDataService.Animations.ById(Settings.VictoryAnimation)?.Name;
        var victorySound = Settings.VictorySfx?.Name is { Length: > 0 } won ? $" while {won} plays, and closes when it ends" : "";
        VictoryStory = "When the last enemy falls, the party has a moment to pick up what dropped. " +
                       (victoryBanner is null ? "Then " : $"Then {victoryBanner} plays in the middle of the screen, and once it's done ") +
                       $"the victory screen opens{victorySound}.";

        var defeatBanner = gameDataService.Animations.ById(Settings.DefeatAnimation)?.Name;
        var defeatSound = Settings.DefeatSfx?.Name is { Length: > 0 } lost ? $" with {lost}" : "";
        var after = Settings.Defeat == DefeatOutcome.Retry ? "the same battle starts again from the beginning" : "the game is over, back to the title or the last save";
        var transitionSounds = Settings.SoundsOf(Settings.BattleTransition);
        var pause = BattleTransitionSounds.BeatOf(Settings.BattleTransition) is null ? 0 : transitionSounds?.Pause ?? 0;
        var length = Math.Round(Settings.BattleTransitionLength * gameDataService.FrameRate) + pause;
        var held = pause > 0 ? $" (with a {pause} ms pause before it {SecondBeatStory(Settings.BattleTransition)})" : "";
        var ambush = Settings.AmbushTint ? " When an enemy catches the party from behind, the screen turns red as it goes." : "";
        BattleStartStory = $"When the party and an enemy touch, {TransitionStory(Settings.BattleTransition)}, starting from the spot where they touched. It takes {length:0} ms{held}, then the battle fades in. " +
                           $"A troop can have its own on the Troops page. Each transition's sounds are set below, so every troop using it sounds the same.{ambush}";

        DefeatStory = "When the whole party falls, " +
                      (defeatBanner is null ? "" : $"{defeatBanner} plays in the middle of the screen, then ") +
                      $"the Game Over screen opens{defeatSound}. Once it's closed, {after}. A battle whose troop says losing doesn't end the game skips all of this, and the story carries on.";
    }

    // what the player sees, in words
    public static string TransitionStory(BattleTransition transition) => transition switch
    {
        BattleTransition.Shatter => "the screen cracks like glass and breaks into shards that fall away",
        BattleTransition.SunFlare => "a bright yellow lens flare blooms and the screen zooms into it",
        BattleTransition.Swirl => "the screen twists into a whirlpool and is drawn in",
        BattleTransition.Mosaic => "big square pixels spread across the screen and grow until it's gone",
        BattleTransition.ZoomBlur => "the screen rushes forward in a blur",
        BattleTransition.Slash => "a bright cut flashes across the screen and the two halves slide apart",
        BattleTransition.InkBleed => "black ink spreads across the screen",
        _ => "the screen fades to black"
    };

    // what happens on a transition's second beat, in words
    private static string SecondBeatStory(BattleTransition transition) => transition switch
    {
        BattleTransition.Shatter => "the glass breaks",
        BattleTransition.Slash => "the halves slide apart",
        _ => "it carries on"
    };

    private static string NameOf(AudioFile? file) => file?.Name is { Length: > 0 } name ? name : None;

    // the file picked in the list: none clears the choice, otherwise the choice is made (keeping its volume and pitch)
    private static AudioFile? Choose(AudioFile? current, string value)
    {
        if (value == None) return null;

        current ??= new AudioFile { Path = "SFX" };
        current.Name = value;
        return current;
    }

    private void Play(AudioFile? file)
    {
        if (file is not { Name: { Length: > 0 } name }) return;

        audioService.PlaySfx(name, file.Volume, file.Pitch);
    }

    private void RefreshVictorySfx()
    {
        OnPropertyChanged(nameof(SelectedVictorySfx));
        OnPropertyChanged(nameof(IsVictorySfxSelected));
        OnPropertyChanged(nameof(VictorySfxVolume));
        OnPropertyChanged(nameof(VictorySfxPitch));
        PlayVictorySfxCommand.RaiseCanExecuteChanged();
    }

    private void RefreshDefeatSfx()
    {
        OnPropertyChanged(nameof(SelectedDefeatSfx));
        OnPropertyChanged(nameof(IsDefeatSfxSelected));
        OnPropertyChanged(nameof(DefeatSfxVolume));
        OnPropertyChanged(nameof(DefeatSfxPitch));
        PlayDefeatSfxCommand.RaiseCanExecuteChanged();
    }

    #endregion
}
