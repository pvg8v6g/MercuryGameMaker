using GameEngine.Services.GameState;
using GameLibrary.Enumerations;
using GameLibrary.Models.TimeOfDay;
using GameLibrary.Services.GameData;

namespace GameEngine.Services.Time;

/// <summary>
/// The game's clock (System page, Day and Night). It runs while the player walks the maps and is kept in the game
/// state, so it is saved. A new game starts at the start hour. With day and night off it is always Day.
/// </summary>
public class TimeOfDayService(IGameDataService gameDataService, IGameStateService gameStateService)
{
    #region Properties

    public TimeOfDaySettings Settings => gameDataService.GameSettings.TimeOfDay;

    public bool Enabled => Settings.Enabled;

    // the time of day in hours, 0 to 24
    public double Hour
    {
        get => gameStateService.Clock ??= Settings.StartHour;
        private set => gameStateService.Clock = ((value % 24) + 24) % 24;
    }

    public DayPhase Phase => Enabled ? Settings.PhaseAt(Hour) : DayPhase.Day;

    #endregion

    #region Methods

    // one update of the game loop while the player is free: the clock moves on unless a Set Time stopped it
    public void Tick()
    {
        if (!Enabled || gameStateService.ClockStopped) return;
        var hoursPerUpdate = 24.0 * gameDataService.FrameRate / (Settings.MinutesPerDay * 60_000.0);
        Hour += hoursPerUpdate;
    }

    // Set Time: puts the clock at the hour, or moves it on by that many hours, and stops or starts it
    public void Set(double hours, bool forward, ClockChange clock)
    {
        Hour = forward ? Hour + hours : hours;
        if (clock != ClockChange.Keep) gameStateService.ClockStopped = clock == ClockChange.Stop;
    }

    #endregion
}
