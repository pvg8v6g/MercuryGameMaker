using GameLibrary.Commands;
using GameLibrary.Enumerations;
using GameLibrary.Models.GameData;
using GameLibrary.Models.Media;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Media;

namespace GameMaker.UX.ViewModels.TermsPage;

/// <summary>
/// The game's words (Settings\GameSettings.data): what it calls Life, Mana and money and the icon beside each, and the
/// menu sounds every list and question shares. Title and saving live on the System page, battle endings on the Battle
/// page, and how text types out on the Dialogue page.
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

    // the files in Media\SFX
    public string[] SfxFiles
    {
        get;
        private set => SetField(ref field, value);
    } = [None];

    // the names the way the menus show them
    public string NamesPreview
    {
        get;
        private set => SetField(ref field, value);
    } = string.Empty;

    public string? SelectedCursorSfx
    {
        get => NameOf(Settings.CursorSfx);
        set
        {
            // the combo box pushes null while its items are swapped, which would wipe the choice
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

    #endregion

    #region Commands

    public RelayCommand PlayCursorSfxCommand => field ??= new RelayCommand(() => Play(Settings.CursorSfx), () => Settings.CursorSfx is not null);

    public RelayCommand PlayConfirmSfxCommand => field ??= new RelayCommand(() => Play(Settings.ConfirmSfx), () => Settings.ConfirmSfx is not null);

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
        OnPropertyChanged(nameof(SelectedCursorSfx));
        OnPropertyChanged(nameof(SelectedConfirmSfx));
        PlayCursorSfxCommand.RaiseCanExecuteChanged();
        PlayConfirmSfxCommand.RaiseCanExecuteChanged();
        RefreshPreview();
        return Task.CompletedTask;
    }

    #endregion

    #region Private Methods

    private void OnSettingsChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => RefreshPreview();

    private void RefreshPreview() =>
        NamesPreview = $"In the menus: 120 / 120 {Settings.LifeName}, 30 / 30 {Settings.ManaName}, and 500 {Settings.MoneyName}.";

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

    #endregion
}
