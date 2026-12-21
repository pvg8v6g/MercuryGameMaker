using GameEngine.Models;
using GameEngine.Services.GameState;
using GameLibrary.Enumerations;
using GameLibrary.Models.GameMaps;
using GameLibrary.Models.Modules;
using GameLibrary.Services.GameData;
using GameLibrary.Utilities;
using MercuryLibrary.ImageComponents;
using Windows.UI;

namespace GameEngine.Scenes;

/// <summary>
/// Every light drawn from code on the map: the ones placed in the editor, the ones its props carry, the ones entities
/// carry on their active page (a guard's torch) and the leader's lantern. Each fades with the time of day by its Shows
/// setting (MapDayNight says how far), and Set Light lights them, puts them out or changes their colour over a fade.
/// What Set Light did is kept by map and name in the game state, so a light stays as it was left, in the save too.
/// </summary>
public class MapLights(IGameDataService gameDataService, IGameStateService gameStateService, MapDayNight mapDayNight, MapGround mapGround)
{
    #region Fields

    private readonly List<Lit> _placed = [];
    private readonly Dictionary<MapEntity, (MapLight Light, Lit Lit)> _carried = [];
    private Lit? _leader;
    private Guid _map;

    #endregion

    #region Properties

    // a Set Light fade is still going on this map
    public bool IsChanging => _placed.Any(x => x.IsChanging) || _leader is { IsChanging: true };

    #endregion

    #region Methods

    public static string Key(Guid map, string name) => $"{map}/{name}";

    // a new map: its placed lights and its props' lights, each with the name Set Light finds it by, as the game state
    // left them
    public void Enter(Guid map, IEnumerable<(PointLight Point, MapLight Light, string? Name)> lights)
    {
        _map = map;
        _placed.Clear();
        _carried.Clear();
        foreach (var (point, light, name) in lights)
        {
            var lit = new Lit(new SceneSprite(point), light, string.IsNullOrEmpty(name) ? null : name);
            if (lit.Name is { } named && gameStateService.LightStates.TryGetValue(Key(map, named), out var state)) lit.Set(state.IsOn, state.Color);
            _placed.Add(lit);
        }

        _leader = gameStateService.LeaderLight is { } lantern ? Carry(lantern) : null;
        Apply();
    }

    // runs every update: fades move on, carried lights follow whoever carries them, and every light is as bright as the
    // time and its switch say
    public void Update(IEnumerable<MapEntity> entities, MapEntity? player)
    {
        foreach (var lit in _placed) lit.Step();
        _leader?.Step();
        FollowCarriers(entities);
        // the lantern follows by the light it was made from: one being put out has already left the game state
        if (_leader is { } leader && player is not null) Follow(leader, leader.Light, player);
        Apply();
    }

    // Set Light on named lights: on this map they fade over the updates, on any other the change is kept for when the
    // player gets there
    public void Change(Guid map, string name, LightSwitch change, string? color, int updates)
    {
        if (string.IsNullOrEmpty(name)) return;

        var key = Key(map, name);
        var state = gameStateService.LightStates.TryGetValue(key, out var kept) ? kept : null;
        var lit = map == _map ? _placed.Where(x => x.Name == name).ToArray() : [];

        // a toggle goes from how the lights are now: the kept state, or the first light's on this map, or the editor's
        var wasOn = state?.IsOn ?? lit.FirstOrDefault()?.IsOn ?? IsOnInEditor(map, name);
        var isOn = change switch
        {
            LightSwitch.TurnOn => true,
            LightSwitch.TurnOff => false,
            LightSwitch.Toggle => !wasOn,
            _ => wasOn
        };
        gameStateService.LightStates[key] = new LightState { IsOn = isOn, Color = color ?? state?.Color };
        foreach (var light in lit) light.FadeTo(isOn, color, updates);
    }

    // Set Light on the leader's lantern: lit, it's a light of the kind (and colour) carried by whoever leads; put out, it
    // fades and is gone
    public void ChangeLeader(LightSwitch change, LightKind kind, string? color, int updates)
    {
        var current = gameStateService.LeaderLight;
        var isOn = change switch
        {
            LightSwitch.TurnOn => true,
            LightSwitch.TurnOff => false,
            LightSwitch.Toggle => current is null,
            _ => current is not null
        };

        if (!isOn)
        {
            gameStateService.LeaderLight = null;
            _leader?.FadeTo(false, null, updates);
            return;
        }

        // a lantern lit afresh (or of another kind) starts dark and fades in; one already lit only changes colour
        if (current is null || current.Kind != kind)
        {
            var lantern = new MapLight { Elevation = 0.25, Shows = LayerShows.Always };
            LightPresets.Apply(lantern, kind);
            if (color is not null) lantern.Color = color;
            gameStateService.LeaderLight = lantern;
            _leader = Carry(lantern);
            _leader.Set(false, null);
            _leader.FadeTo(true, null, updates);
            return;
        }

        if (color is null) return;
        current.Color = color;
        _leader?.FadeTo(true, color, updates);
    }

    // every light shining now and who carries it (none for a placed light or a prop's), for the shadows characters throw
    public IEnumerable<(PointLight Light, MapEntity? Carrier)> Shining(MapEntity? player)
    {
        foreach (var lit in _placed) yield return ((PointLight) lit.Sprite.Picture, null);
        foreach (var (entity, (_, lit)) in _carried) yield return ((PointLight) lit.Sprite.Picture, entity);
        if (_leader is { } leader) yield return ((PointLight) leader.Sprite.Picture, player);
    }

    public IEnumerable<SceneSprite> Sprites()
    {
        foreach (var lit in _placed) yield return lit.Sprite;
        foreach (var (_, lit) in _carried.Values) yield return lit.Sprite;
        if (_leader is { } leader) yield return leader.Sprite;
    }

    #endregion

    #region Private Methods

    // whether the named lights start lit on a map, as the editor made them
    private bool IsOnInEditor(Guid map, string name)
    {
        var gameMap = gameDataService.GameMaps.FirstOrDefault(x => x.Guid == map);
        return gameMap?.Lights.FirstOrDefault(x => x.Name == name)?.IsOn ?? true;
    }

    // a light someone carries: placed by Follow every update
    private Lit Carry(MapLight light)
    {
        var point = LightBuilder.Create(light, mapGround.Heights, mapGround.RowsPerLevel, gameDataService.ScaleFactor);
        return new Lit(new SceneSprite(point), light, null);
    }

    // entities carry the light of their active page while they're on the map; a page without one puts it away
    private void FollowCarriers(IEnumerable<MapEntity> entities)
    {
        var carrying = new HashSet<MapEntity>();
        foreach (var entity in entities)
        {
            if (entity.IsErased || entity.GetModule<LightModule>() is not { } module) continue;

            if (!_carried.TryGetValue(entity, out var carried) || carried.Light != module.Light)
            {
                carried = (module.Light, Carry(module.Light));
                _carried[entity] = carried;
            }

            Follow(carried.Lit, module.Light, entity);
            carrying.Add(entity);
        }

        foreach (var gone in _carried.Keys.Where(x => !carrying.Contains(x)).ToArray()) _carried.Remove(gone);
    }

    // the light stands over the middle of the carrier's feet, moved by its X/Y and held up at its Elevation. Without
    // heights it's drawn where it's held
    private void Follow(Lit lit, MapLight light, MapEntity carrier)
    {
        var scale = gameDataService.ScaleFactor;
        var tile = gameDataService.GridSize * scale;
        double feetX, feetY;
        if (carrier.State<CharacterImageState>().Sprite is { } sprite)
        {
            feetX = sprite.X + (sprite.Width * scale / 2.0);
            feetY = sprite.Y + (sprite.Height * scale);
        }
        else if (carrier.GetModule<PositionModule>() is { } position)
        {
            feetX = position.X + (tile / 2.0);
            feetY = position.Y + tile;
        }
        else
        {
            return;
        }

        var point = (PointLight) lit.Sprite.Picture;
        var heights = mapGround.Heights;
        point.Heights = heights;
        point.GroundX = (float) ((feetX / scale) + light.X);
        point.GroundY = (float) ((feetY / scale) - 1 + light.Y);
        point.Elevation = (float) light.Elevation;
        LightBuilder.SetFooting(point, new System.Numerics.Vector2(point.GroundX, point.GroundY), (float) (light.Elevation * mapGround.RowsPerLevel));
        if (heights is null) point.GroundY -= (float) (light.Elevation * mapGround.RowsPerLevel);
    }

    private void Apply()
    {
        foreach (var lit in _placed) lit.Apply(mapDayNight.LightsLevel(lit.Light.Shows));
        foreach (var (_, lit) in _carried.Values) lit.Apply(mapDayNight.LightsLevel(lit.Light.Shows));
        if (_leader is { } leader)
        {
            leader.Apply(1);

            // a lantern put out is dropped once it has faded
            if (gameStateService.LeaderLight is null && !leader.IsChanging) _leader = null;
        }
    }

    #endregion

    #region Types

    // one light on the map: its sprite, the light it was made from, and how far it's lit (Set Light fades it)
    private sealed class Lit(SceneSprite sprite, MapLight light, string? name)
    {
        private float _on = light.IsOn ? 1 : 0;
        private float _from;
        private float _to;
        private Color _color = light.Color.ToColorOr(Microsoft.UI.Colors.White);
        private Color _fromColor;
        private Color _toColor;
        private int _left;
        private int _length;

        public SceneSprite Sprite => sprite;

        public MapLight Light => light;

        public string? Name => name;

        public bool IsOn => _left > 0 ? _to > 0 : _on > 0;

        public bool IsChanging => _left > 0;

        // as the game state left it, straight away
        public void Set(bool isOn, string? color)
        {
            _left = 0;
            _on = isOn ? 1 : 0;
            if (color is not null) _color = color.ToColorOr(_color);
        }

        public void FadeTo(bool isOn, string? color, int updates)
        {
            _from = _on;
            _to = isOn ? 1 : 0;
            _fromColor = _color;
            _toColor = color?.ToColorOr(_color) ?? _color;
            _length = Math.Max(0, updates);
            _left = _length;
            if (_left == 0)
            {
                _on = _to;
                _color = _toColor;
            }
        }

        public void Step()
        {
            if (_left <= 0) return;

            _left--;
            var t = _length > 0 ? 1f - ((float) _left / _length) : 1f;
            _on = _from + ((_to - _from) * t);
            _color = GameLibrary.Models.TimeOfDay.TimeOfDaySettings.Lerp(_fromColor, _toColor, t);
        }

        // level: how far the time of day shows it (by its Shows setting)
        public void Apply(float level)
        {
            var point = (PointLight) sprite.Picture;
            point.Color = _color;
            point.Intensity = (float) light.Intensity * level * _on;
        }
    }

    #endregion
}
