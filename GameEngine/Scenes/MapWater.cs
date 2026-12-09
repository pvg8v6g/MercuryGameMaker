using GameEngine.Services.GameState;
using GameLibrary.Models.GameMaps;
using MercuryLibrary.ImageComponents;

namespace GameEngine.Scenes;

/// <summary>
/// The water of the map that's up, and its level. Set Water Level eases the level to a new height over a number of
/// updates so the player can watch it drain or fill; a level set on another map is simply kept for when the player gets
/// there. Every level a page has set is kept in the game state (and the save) by map, and a map uses it when it loads in
/// place of the level the editor gave it.
/// </summary>
public class MapWater(IGameStateService gameStateService)
{
    #region Fields

    private Water? _water;
    private Guid _map;
    private double _from;
    private double _to;
    private int _updates;
    private int _elapsed;

    #endregion

    #region Properties

    public bool IsChanging => _water is not null && _elapsed < _updates;

    #endregion

    #region Methods

    // a map just loaded: its water starts at the level a page left it at, if one did, with the ground dry
    public void Enter(GameMap map, Water? water)
    {
        _water = water;
        _map = map.Guid;
        _updates = 0;
        _elapsed = 0;
        if (water is null) return;

        if (gameStateService.WaterLevels.TryGetValue(map.Guid, out var level)) water.Level = (float) level;
        water.DryOut();
    }

    // Set Water Level: the map that's up eases there over this many updates, any other map just keeps the new level
    public void Change(Guid map, double level, int updates)
    {
        gameStateService.WaterLevels[map] = level;
        if (_water is null || map != _map) return;

        _from = _water.Level;
        _to = level;
        _updates = Math.Max(0, updates);
        _elapsed = 0;
        if (_updates == 0) _water.Level = (float) level;
    }

    // one update of a level change, eased in and out
    public void Update()
    {
        if (!IsChanging) return;

        _elapsed++;
        var t = (double) _elapsed / _updates;
        var eased = t * t * (3 - (2 * t));
        _water!.Level = (float) (_from + ((_to - _from) * eased));
    }

    #endregion
}
