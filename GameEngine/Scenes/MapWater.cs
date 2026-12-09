using GameEngine.Models;
using GameEngine.Services.GameState;
using GameLibrary.Models.GameMaps;
using GameLibrary.Utilities;
using MercuryLibrary.ImageComponents;

namespace GameEngine.Scenes;

/// <summary>
/// The water of the map that's up, and the levels of its bodies of water (water areas sharing a name). Set Water Level
/// eases one body to a new height over a number of updates so the player can watch it drain or fill; a level set on
/// another map is simply kept for when the player gets there. Every level a page has set is kept in the game state (and
/// the save) by map and body, and a map uses it when it loads in place of the level the editor gave that body.
/// </summary>
public class MapWater(IGameStateService gameStateService)
{
    #region Fields

    private readonly Dictionary<string, LevelChange> _changes = [];
    private Guid _map;
    private SceneSprite? _spray;

    #endregion

    #region Properties

    // the water of the map that's up, none when it has no water areas
    public Water? Water { get; private set; }

    public bool IsChanging => _changes.Count > 0;

    #endregion

    #region Methods

    // where Set Water Level keeps a body's level, by map and body
    public static string Key(Guid map, string body) => $"{map}/{body}";

    public bool IsBodyChanging(string body) => _changes.ContainsKey(body);

    // a map just loaded: each body starts at the level a page left it at, if one did, with the ground dry
    public void Enter(GameMap map, Water? water)
    {
        Water = water;
        _map = map.Guid;
        _changes.Clear();
        _spray = water is null ? null : new SceneSprite(water.Spray);
        if (water is null) return;

        _spray!.Picture.Z = WaterBuilder.SprayZ;
        foreach (var (body, _) in WaterBuilder.Bodies(map))
        {
            if (gameStateService.WaterLevels.TryGetValue(Key(map.Guid, body), out var level)) water.SetLevel(body, (float) level);
        }

        water.DryOut();
    }

    // Set Water Level: a body on the map that's up eases there over this many updates, one on any other map just keeps
    // the new level
    public void Change(Guid map, string body, double level, int updates)
    {
        gameStateService.WaterLevels[Key(map, body)] = level;
        if (Water is null || map != _map) return;

        if (updates <= 0)
        {
            Water.SetLevel(body, (float) level);
            _changes.Remove(body);
            return;
        }

        _changes[body] = new LevelChange(Water.LevelOf(body), level, updates);
    }

    // one update of every level change, eased in and out
    public void Update()
    {
        if (Water is null) return;

        foreach (var (body, change) in _changes.ToArray())
        {
            change.Elapsed++;
            var t = (double) change.Elapsed / change.Updates;
            var eased = t * t * (3 - (2 * t));
            Water.SetLevel(body, (float) (change.From + ((change.To - change.From) * eased)));
            if (change.Elapsed >= change.Updates) _changes.Remove(body);
        }
    }

    // the drops splashes throw up, drawn over the characters
    public IEnumerable<SceneSprite> Sprites() => _spray is null ? [] : [_spray];

    #endregion

    #region Types

    private sealed class LevelChange(double from, double to, int updates)
    {
        public double From => from;

        public double To => to;

        public int Updates => updates;

        public int Elapsed { get; set; }
    }

    #endregion
}
