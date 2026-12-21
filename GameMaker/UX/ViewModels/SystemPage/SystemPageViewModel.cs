using System.Collections.ObjectModel;
using GameLibrary.Commands;
using GameLibrary.Models.GameData;
using GameLibrary.Models.TimeOfDay;
using GameLibrary.Services.GameData;
using GameMaker.UX.Models.SystemPage;

namespace GameMaker.UX.ViewModels.SystemPage;

/// <summary>
/// The game as a whole (Settings\GameSettings.data): the name on the title screen, how many save slots the player has,
/// the volume and pitch a sound starts with when it's picked anywhere in the editor, day and night, and character shadows.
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

    public TimeOfDaySettings TimeOfDay => Settings.TimeOfDay;

    public ShadowSettings Shadows => Settings.Shadows;

    // the number box works in doubles, the setting in whole lights
    public double ShadowLights
    {
        get => Shadows.MostLights;
        set
        {
            if (double.IsNaN(value) || (int) Math.Round(value) == Shadows.MostLights) return;
            Shadows.MostLights = (int) Math.Round(value);
            OnPropertyChanged();
        }
    }

    // the four times of day, in the order the day goes through them
    public ObservableCollection<DayPhaseRow> Phases { get; } = [];

    #endregion

    #region Commands

    public RelayCommand ResetPhasesCommand => field ??= new RelayCommand(ResetPhases);

    #endregion

    #region Actions

    protected override Task LoadedAction()
    {
        OnPropertyChanged(nameof(Settings));
        OnPropertyChanged(nameof(SaveSlots));
        OnPropertyChanged(nameof(TimeOfDay));
        OnPropertyChanged(nameof(Shadows));
        OnPropertyChanged(nameof(ShadowLights));
        RebuildPhases();
        return Task.CompletedTask;
    }

    #endregion

    #region Private Methods

    // back to the starting tints and hours
    private void ResetPhases()
    {
        TimeOfDay.Phases = TimeOfDaySettings.DefaultPhases();
        RebuildPhases();
    }

    private void RebuildPhases()
    {
        Phases.Clear();
        foreach (var phase in TimeOfDay.Phases.OrderBy(x => x.Phase)) Phases.Add(new DayPhaseRow(phase));
    }

    #endregion
}
