using GameLibrary.Models.GameData;
using GameLibrary.Services.GameData;

namespace GameMaker.UX.ViewModels.SystemPage;

/// <summary>
/// The game as a whole (Settings\GameSettings.data): the name on the title screen, how many save slots the player has,
/// and the volume and pitch a sound starts with when it's picked anywhere in the editor.
/// </summary>
public class SystemPageViewModel(IGameDataService gameDataService) : BaseViewModel
{
    #region Properties

    // the settings are replaced when a game loads, so the page reads them fresh each time it opens
    public GameSettings Settings => gameDataService.GameSettings;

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

    #endregion

    #region Actions

    protected override Task LoadedAction()
    {
        OnPropertyChanged(nameof(Settings));
        OnPropertyChanged(nameof(SaveSlots));
        return Task.CompletedTask;
    }

    #endregion
}
