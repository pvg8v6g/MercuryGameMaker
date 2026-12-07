using GameEngine.Models;
using GameEngine.Pages;
using GameEngine.Services.GameState;
using GameEngine.Services.Talk;
using GameEngine.Systems;
using GameLibrary.Models.Actions;
using GameLibrary.Services.GameData;

namespace GameEngine.Scenes;

/// <summary>
/// Field balloons (DialogueSystem.md 5): a party member standing on the map as a person (at camp), whose page talks to
/// them, shows the talk balloon over their head while they have something new to say. It plays again once it has
/// been gone for the game's gap (Seconds between balloons, Relationships settings), for as long as that lasts. Checked
/// twice a second, not every update; nothing shows while the player is busy, where talking is blocked, or when the game
/// has no talk balloon set.
/// </summary>
public class TalkBalloons(
    IGameDataService gameDataService,
    IGameStateService gameStateService,
    TalkBoardService talkBoardService,
    BalloonSystem balloonSystem)
{
    #region Constants

    private const int CheckEvery = 30;

    #endregion

    #region Fields

    private int _timer;

    // updates counted while the map runs, and when each person's balloon was last seen on screen
    private long _clock;
    private readonly Dictionary<MapEntity, long> _lastShown = [];

    #endregion

    #region Methods

    // called once an update while the map runs
    public void Update()
    {
        _clock++;
        if (++_timer < CheckEvery) return;
        _timer = 0;

        // people from a map that's gone are forgotten
        foreach (var gone in _lastShown.Keys.Where(x => !gameStateService.MapEntities.Contains(x)).ToArray()) _lastShown.Remove(gone);

        if (gameDataService.Relationships.TalkBalloonId is not { } balloon || gameStateService.IsPlayerBusy || gameStateService.Battle is not null) return;
        if (!talkBoardService.IsOn || talkBoardService.IsBlocked) return;

        var gap = gameDataService.Updates(gameDataService.Relationships.TalkBalloonSeconds * 1000);
        foreach (var entity in gameStateService.MapEntities)
        {
            if (entity.IsErased) continue;
            if (balloonSystem.IsShowing(entity))
            {
                _lastShown[entity] = _clock;
                continue;
            }

            if (_lastShown.TryGetValue(entity, out var shown) && _clock - shown < gap) continue;
            if (entity.ActivePage?.Actions.OfType<TalkAction>().FirstOrDefault() is not { ActorId: { } actor }) continue;
            if (!talkBoardService.HasNew(actor)) continue;

            balloonSystem.Show(entity, balloon);
            _lastShown[entity] = _clock;
        }
    }

    #endregion
}
