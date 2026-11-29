using GameLibrary.Commands;
using GameLibrary.Enumerations;
using GameLibrary.Models.GameData;
using GameLibrary.Models.Media;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Media;
using GameLibrary.Utilities.Collections;

namespace GameMaker.UX.ViewModels.TermsPage;

/// <summary>
/// The words and icons the game uses for Life, Mana and money, the banners and sound effects that end a battle, and
/// what a lost battle leads to (Settings\GameSettings.data), so a game can call them HP and MP, Magic, Gold and so on.
/// Each card says in plain words what the player will see: the names as the menus show them, and what happens, step by
/// step, when a battle is won or lost.
/// </summary>
public class TermsPageViewModel(IGameDataService gameDataService, IMediaService mediaService, IAudioService audioService) : BaseViewModel
{
    #region Constants

    private const string None = "(None)";

    #endregion

    #region Fields

    private GameSettings? _watched;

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

    // the names the way the menus show them
    public string NamesPreview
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
        RefreshStories();
        RefreshVictorySfx();
        RefreshDefeatSfx();
        return Task.CompletedTask;
    }

    #endregion

    #region Private Methods

    private void OnSettingsChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => RefreshStories();

    private void RefreshStories()
    {
        NamesPreview = $"In the menus: 120 / 120 {Settings.LifeName}, 30 / 30 {Settings.ManaName}, and 500 {Settings.MoneyName}.";

        var victoryBanner = gameDataService.Animations.ById(Settings.VictoryAnimation)?.Name;
        var victorySound = Settings.VictorySfx?.Name is { Length: > 0 } won ? $" while {won} plays, and closes when it ends" : "";
        VictoryStory = "When the last enemy falls, the party has a moment to pick up what dropped. " +
                       (victoryBanner is null ? "Then " : $"Then {victoryBanner} plays in the middle of the screen, and once it's done ") +
                       $"the victory screen opens{victorySound}.";

        var defeatBanner = gameDataService.Animations.ById(Settings.DefeatAnimation)?.Name;
        var defeatSound = Settings.DefeatSfx?.Name is { Length: > 0 } lost ? $" with {lost}" : "";
        var after = Settings.Defeat == DefeatOutcome.Retry ? "the same battle starts again from the beginning" : "the game is over, back to the title or the last save";
        DefeatStory = "When the whole party falls, " +
                      (defeatBanner is null ? "" : $"{defeatBanner} plays in the middle of the screen, then ") +
                      $"the Game Over screen opens{defeatSound}. Once it's closed, {after}. A battle whose troop says losing doesn't end the game skips all of this, and the story carries on.";
    }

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
