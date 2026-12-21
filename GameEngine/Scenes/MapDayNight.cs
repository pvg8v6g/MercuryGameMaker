using GameEngine.Models;
using GameEngine.Services.Time;
using GameLibrary.Enumerations;
using GameLibrary.Models.GameMaps;
using GameLibrary.Models.TimeOfDay;
using GameLibrary.Utilities;
using MercuryLibrary.ImageComponents;
using Windows.UI;

namespace GameEngine.Scenes;

/// <summary>
/// Day and night on the map: the clock's tint darkens the map and everyone on it through a light map, and the Still
/// and Light layers push that darkness back, so a lamp shows the ground around it as it looks by day (in its own
/// colour) and never brighter; a little of each light is added on top as a glow. The layers set to show at night or by
/// day fade with the time. An interior isn't tinted unless its map says so, and its lights are drawn as before. Set Time fades the tint and the lights to the new time; a new map
/// shows its time straight away (the screen is black while it loads). A map with Darkness (a cave) is that dark at any
/// hour, with or without day and night: the darker of it and the clock's tint shows, and its lights are always lit.
/// The lights drawn from code (MapLights) ask LightsLevel how far to show.
/// </summary>
public class MapDayNight(TimeOfDayService timeOfDay)
{
    #region Constants

    // over the map, its parallax and everyone on it, under the light layers and the lights drawn from code (200)
    private const int TintZ = LightBuilder.TintZ;

    // the share of each light also added over the scene, so flames still look hot
    private const float Glow = LightBuilder.Glow;

    #endregion

    #region Fields

    // covers the whole screen whatever its position, the lights anywhere in the scene push it back
    private readonly LightMap _lightMap = new() { Z = TintZ, Glow = Glow };

    private SceneSprite? _sprite;
    private bool _tinted;

    // the map's own darkness at any hour (white when it has none)
    private Color _dark = Microsoft.UI.Colors.White;
    private bool _isDark;

    // the map's layers that follow the time, with the opacity each was loaded at
    private (PictureBox Picture, float Opacity, LayerShows Shows, bool Flickers)[] _layers = [];

    // Set Time's fade: the look it started from and the updates left
    private Color _fromTint = Microsoft.UI.Colors.White;
    private double _fromLights;
    private int _fadeLeft;
    private int _fadeLength;

    // what's showing now
    private Color _tint = Microsoft.UI.Colors.White;
    private double _lights;

    #endregion

    #region Properties

    public bool IsChanging => _fadeLeft > 0;

    #endregion

    #region Methods

    // a new map: whether it is tinted and which of its layers follow the time, shown at the time straight away
    public void Enter(GameMap map, IEnumerable<(PictureBox Picture, LayerShows Shows, bool Flickers)> layers)
    {
        _tinted = map.DayTint switch
        {
            MapDayTint.On => true,
            MapDayTint.Off => false,
            _ => !map.Interior
        };
        _isDark = map.Darkness > 0;
        _dark = LightBuilder.Darkness(map);
        _layers = [.. layers.Where(x => x.Shows != LayerShows.Always).Select(x => (x.Picture, x.Picture.Opacity, x.Shows, x.Flickers))];
        _fadeLeft = 0;
        Look();
        Apply();
    }

    // runs every update: the clock moves on while the player is free, then the tint and the lights follow it
    public void Update(bool clockRuns)
    {
        if (clockRuns) timeOfDay.Tick();
        if (_fadeLeft > 0) _fadeLeft--;
        Look();
        Apply();
    }

    // Set Time: the clock jumps, the tint and the lights fade from what showed to the new time
    public void Change(double hours, bool forward, ClockChange clock, int fadeUpdates)
    {
        _fromTint = _tint;
        _fromLights = _lights;
        timeOfDay.Set(hours, forward, clock);
        _fadeLength = Math.Max(0, fadeUpdates);
        _fadeLeft = _fadeLength;
        Look();
        Apply();
    }

    // how far a layer that follows the time shows, as a share of its own opacity (1 for any other picture)
    public float Level(PictureBox picture)
    {
        foreach (var layer in _layers)
        {
            if (layer.Picture == picture) return Level(layer.Shows);
        }

        return 1;
    }

    public IEnumerable<SceneSprite> Sprites()
    {
        if (!_isDark && (!timeOfDay.Enabled || !_tinted)) yield break;

        _sprite ??= new SceneSprite(_lightMap);
        yield return _sprite;
    }

    #endregion

    #region Private Methods

    // the clock's look now, part way from the old one while Set Time fades
    private void Look()
    {
        var (tint, lights) = timeOfDay.Enabled ? timeOfDay.Settings.LookAt(timeOfDay.Hour) : (Microsoft.UI.Colors.White, 0.0);
        if (_fadeLeft > 0 && _fadeLength > 0)
        {
            var t = 1.0 - ((double) _fadeLeft / _fadeLength);
            tint = TimeOfDaySettings.Lerp(_fromTint, tint, t);
            lights = _fromLights + ((lights - _fromLights) * t);
        }

        _tint = tint;
        _lights = lights;
    }

    // the clock's tint where the map follows it, darkened by the map's own darkness
    private Color Ambient()
    {
        var tint = timeOfDay.Enabled && _tinted ? _tint : Microsoft.UI.Colors.White;
        return !_isDark ? tint : LightBuilder.Darker(tint, _dark);
    }

    // the flickering layers are set by the flicker, which asks Level; the steady ones are set here
    private void Apply()
    {
        _lightMap.Ambient = Ambient();
        foreach (var layer in _layers.Where(x => !x.Flickers)) layer.Picture.Opacity = layer.Opacity * Level(layer.Shows);
    }

    // how far a light drawn from code (MapLights) shows by its Shows setting, the same as a layer set that way
    public float LightsLevel(LayerShows shows) => Level(shows);

    // with day and night off every layer shows as it is, unless the map is dark
    // and on a dark map it is always night for them
    private float Level(LayerShows shows)
    {
        if (!timeOfDay.Enabled && !_isDark) return 1;

        var lights = _isDark ? 1.0 : _lights;
        return shows switch
        {
            LayerShows.AtNight => (float) lights,
            LayerShows.ByDay => (float) (1.0 - lights),
            _ => 1
        };
    }

    #endregion
}
