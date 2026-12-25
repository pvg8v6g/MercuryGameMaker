using GameEngine.Models;
using GameEngine.Services.GameState;
using GameLibrary.Models.Areas;
using GameLibrary.Models.GameMaps;
using GameLibrary.Utilities;
using MercuryLibrary.ImageComponents;

namespace GameEngine.Scenes;

/// <summary>
/// The water of the map that's up (one for each look its water areas have) and the levels of its bodies of water (water
/// areas sharing a name). Set Water Level eases one body to a new height over a number of updates so the player can
/// watch it drain or fill; a level set on another map is simply kept for when the player gets there. Every level a page
/// has set is kept in the game state (and the save) by map and body, and a map uses it when it loads in place of the
/// level the editor gave that body.
/// </summary>
public class MapWater(IGameStateService gameStateService)
{
    #region Fields

    private readonly Dictionary<string, LevelChange> _changes = [];
    private readonly Dictionary<string, Water> _bodies = [];
    private readonly List<SceneSprite> _sprays = [];
    private MapArea[] _areas = [];
    private (MapArea Area, Water Water)[] _stops = [];
    private Water[] _waters = [];
    private Guid _map;

    #endregion

    #region Properties

    public bool HasWater => _waters.Length > 0;

    // whether any water on the map stops walking where it's too deep
    public bool StopsWalking => _stops.Length > 0;

    // a new number for every map that loads, and for every change of a water level
    public int MapVersion { get; private set; }

    public int LevelVersion { get; private set; }

    public bool IsChanging => _changes.Count > 0;

    // what's under the water of someone wading or a prop standing in it, drawn just before the map's water
    public int UnderwaterZ => _waters.Length > 0 ? _waters[0].Z - 1 : WaterBuilder.UnderwaterZ;

    #endregion

    #region Methods

    // where Set Water Level keeps a body's level, by map and body
    public static string Key(Guid map, string body) => $"{map}/{body}";

    public bool IsBodyChanging(string body) => _changes.ContainsKey(body);

    // a map just loaded: each body starts at the level a page left it at, if one did, with the ground dry
    public void Enter(GameMap map, IReadOnlyList<(WaterLook Look, Water Water)> waters)
    {
        _map = map.Guid;
        _changes.Clear();
        _bodies.Clear();
        _sprays.Clear();
        _waters = [.. waters.Select(x => x.Water)];
        _areas = [.. map.Areas.Where(WaterBuilder.IsWater)];
        foreach (var water in _waters)
        {
            var spray = new SceneSprite(water.Spray);
            spray.Picture.Z = WaterBuilder.SprayZ;
            _sprays.Add(spray);
        }

        // each body is drawn by the water of its areas' look
        foreach (var area in map.Areas.Where(WaterBuilder.IsWater))
        {
            var body = WaterBuilder.Body(area);
            var look = WaterBuilder.Look(area);
            if (!_bodies.ContainsKey(body) && waters.FirstOrDefault(x => x.Look == look).Water is { } water) _bodies[body] = water;
        }

        foreach (var (body, water) in _bodies)
        {
            if (gameStateService.WaterLevels.TryGetValue(Key(map.Guid, body), out var level)) water.SetLevel(body, (float) level);
        }

        foreach (var water in _waters) water.DryOut();
        _stops = [.. _areas.Where(x => x.StopsWalking && _bodies.ContainsKey(WaterBuilder.Body(x))).Select(x => (x, _bodies[WaterBuilder.Body(x)]))];
        MapVersion++;
        LevelVersion++;
    }

    // Set Water Level: a body on the map that's up eases there over this many updates, one on any other map just keeps
    // the new level
    public void Change(Guid map, string body, double level, int updates)
    {
        gameStateService.WaterLevels[Key(map, body)] = level;
        if (map != _map || !_bodies.TryGetValue(body, out var water)) return;

        if (updates <= 0)
        {
            water.SetLevel(body, (float) level);
            LevelVersion++;
            _changes.Remove(body);
            return;
        }

        _changes[body] = new LevelChange(water.LevelOf(body), level, updates);
    }

    // one update of every level change, eased in and out
    public void Update()
    {
        if (_changes.Count > 0) LevelVersion++;
        foreach (var (body, change) in _changes.ToArray())
        {
            change.Elapsed++;
            var t = (double) change.Elapsed / change.Updates;
            var eased = t * t * (3 - (2 * t));
            if (_bodies.TryGetValue(body, out var water)) water.SetLevel(body, (float) (change.From + ((change.To - change.From) * eased)));
            if (change.Elapsed >= change.Updates) _changes.Remove(body);
        }
    }

    // how deep the water is at a point (unscaled map pixels), 0 or less where it's dry
    public float DepthAt(float x, float y) => _waters.Length == 0 ? 0 : _waters.Max(water => water.DepthAt(x, y));

    // which way and how fast the water runs at a point (unscaled map pixels), map pixels a second
    public System.Numerics.Vector2 FlowAt(float x, float y)
    {
        foreach (var water in _waters)
        {
            if (water.DepthAt(x, y) > 0) return water.FlowAt(x, y);
        }

        return System.Numerics.Vector2.Zero;
    }

    // how deep the water is around someone standing at a point (unscaled map pixels) on a level: none when they are up on
    // something over it (a bridge), above the banks of every water area there
    public float WadingDepth(float x, float y, double level)
    {
        if (_waters.Length == 0) return 0;

        var under = _areas.Any(area => area.Contains(x, y) && level <= area.Level + 0.01);
        return under ? DepthAt(x, y) : 0;
    }

    // how much deeper than it can be walked in the water is for someone on a level with their feet at a point (unscaled map
    // pixels), 0 or less where they can stand. Like wading, water under a bridge they're up on doesn't count
    public float OverLimit(float x, float y, double level)
    {
        var over = 0f;
        foreach (var (area, water) in _stops)
        {
            if (level <= area.Level + 0.01 && area.Contains(x, y)) over = Math.Max(over, water.DepthAt(x, y) - (float) area.WalkDepth);
        }

        return over;
    }

    // someone standing in the water with their feet at a point (unscaled map pixels), the front of them at the
    // waterline that high up the screen and how wide they are there: the water rises against them in a rim of light
    // and its ripples leave them
    public void Wade(object key, float x, float feetY, float waterlineY, float width)
    {
        foreach (var water in _waters)
        {
            if (water.DepthAt(x, feetY) > 0) water.SetContact(key, x, waterlineY, width);
            else water.RemoveContact(key);
        }
    }

    public void Leave(object key)
    {
        foreach (var water in _waters) water.RemoveContact(key);
    }

    // a splash in whichever water is at the point, nothing where it's dry
    public bool Splash(float x, float y, float size)
    {
        foreach (var water in _waters)
        {
            if (water.DepthAt(x, y) > 0) return water.Splash(x, y, size);
        }

        return false;
    }

    // the drops splashes throw up, drawn over the characters
    public IEnumerable<SceneSprite> Sprites() => _sprays;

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
