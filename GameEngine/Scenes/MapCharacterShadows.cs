using System.Numerics;
using GameEngine.Models;
using GameEngine.Services.GameState;
using GameEngine.Services.Time;
using GameLibrary.Enumerations;
using GameLibrary.Models.GameData;
using GameLibrary.Models.GameMaps;
using GameLibrary.Models.Modules;
using GameLibrary.Services.GameData;
using GameLibrary.Utilities;
using MercuryLibrary.ImageComponents;
using Microsoft.UI;

namespace GameEngine.Scenes;

/// <summary>
/// The shadows every character throws (System page, Shadows), drawn by the library's CharacterShadow from the
/// character's own picture: a soft oval under the feet, the sun's shadow by day and the moon's by night on outdoor maps
/// (turning from west to north to east as the sun crosses the sky, long at sunrise and sunset, short at midday, dulled by
/// weather and gone in a cliff's cast shadow), and a shadow thrown away from each nearby light that reaches them
/// (lights blocked by a wall throw none). CharacterImageSystem asks for them every update, after the character is placed.
/// </summary>
public class MapCharacterShadows(
    IGameDataService gameDataService,
    IGameStateService gameStateService,
    TimeOfDayService timeOfDay,
    MapDayNight mapDayNight,
    MapLights mapLights,
    MapWeather mapWeather,
    MapGround mapGround)
{
    #region Constants

    // the sun's shadow is this long at midday and this long at the horizon, as a share of the character's height
    private const float NoonLength = 0.3f;
    private const float HorizonLength = 1.5f;

    // a light's shadow is never shorter or longer than this
    private const float ShortestLight = 0.3f;
    private const float LongestLight = 1.6f;

    // how much of the sun's shadow weather takes away at its heaviest
    private const double WeatherDulls = 0.85;

    // the share of the picture's height a character stands, and where the light is judged on them (their chest)
    private const double Tall = 0.85;
    private const double Chest = 0.4;

    // the share of the picture's width the oval under the feet takes, and how flat it is
    private const float ContactShare = 0.5f;
    private const float ContactFlatness = 0.35f;

    // the sun rises and sets this far into the day's first and last light (hours), when there's no Dawn or Night
    private const double DefaultSunrise = 6;
    private const double DefaultSunset = 20;

    #endregion

    #region Fields

    private bool _outdoors;

    #endregion

    #region Methods

    // a new map: the sun and moon only show outdoors, and never on a map with Darkness
    public void Enter(GameMap map)
    {
        _outdoors = !map.Interior && map.Darkness <= 0;
    }

    // the character's shadows this update: none when they're hidden, erased, wading or set to throw none
    public void Shade(MapEntity entity, CharacterImageState state, SceneSprite sprite, CharacterImageModule image, float exposure)
    {
        var settings = gameDataService.GameSettings.Shadows;
        if (!settings.Enabled || !image.CastsShadow || entity.IsErased || state.Wading || sprite.Picture.Opacity <= 0 || sprite.Picture.Viewport is not { } viewport)
        {
            state.Shadow = null;
            return;
        }

        var shadowSprite = state.Shadow ??= new SceneSprite(new CharacterShadow());
        var shadow = (CharacterShadow) shadowSprite.Picture;
        var picture = sprite.Picture;
        shadow.ImagePath = picture.ImagePath;
        shadow.Viewport = viewport;
        shadow.ScaleX = picture.ScaleX;
        shadow.ScaleY = picture.ScaleY;
        shadow.Opacity = picture.Opacity;
        shadow.Z = picture.Z;
        shadow.GroundRow = picture.GroundRow;
        shadow.Color = settings.Color.ToColorOr(Colors.Black);
        shadow.Contact = (float) settings.Contact;
        shadow.ContactWidth = (float) viewport.Width * ContactShare;
        shadow.ContactHeight = shadow.ContactWidth * ContactFlatness;

        shadowSprite.X = sprite.X;
        shadowSprite.Y = sprite.Y;
        shadowSprite.Width = sprite.Width;
        shadowSprite.Height = sprite.Height;
        shadowSprite.Tier = sprite.Tier;
        // just before the character, so it's drawn under them and over the ground they stand on
        shadowSprite.SortY = sprite.SortY - 0.01;

        var casts = new List<ShadowCast>();
        if (settings.Sun && _outdoors && Sky(settings, exposure) is { } sky) casts.Add(sky);
        if (settings.Lights && settings.MostLights > 0) casts.AddRange(Lights(settings, entity, state, sprite, viewport.Height));
        shadow.Casts = casts;
    }

    #endregion

    #region Private Methods

    // the sun by day, the moon by night: where it is in its arc across the sky sets the shadow's way and length.
    // Standing in a cliff's cast shadow (exposure below 0) there's no sun to throw one
    private ShadowCast? Sky(ShadowSettings settings, float exposure)
    {
        var hour = timeOfDay.Enabled ? timeOfDay.Hour : settings.SunHour;
        var (rise, set) = SunHours();
        var day = Span(rise, set, hour);
        if (day is null && !settings.Moon) return null;
        var (t, strength) = day is { } d ? (d, settings.SunStrength) : (Span(set, rise + 24, hour) ?? Span(set - 24, rise, hour) ?? 0.5, settings.MoonStrength);

        // how high in the sky, 0 at the horizon and 1 overhead; the shadow fades in as it clears the horizon
        var up = Math.Sin(Math.PI * t);
        var showing = SmoothStep(0.0, 0.15, up);
        var opacity = strength * showing * (1.0 - (mapWeather.Overcast * WeatherDulls)) * (1.0 + Math.Min(exposure, 0f));
        if (opacity <= 0.005) return null;

        // it falls west in the morning, north at midday and east in the evening (0 east, 90 south)
        var direction = (float) (180.0 + (180.0 * t));
        var length = NoonLength + ((HorizonLength - NoonLength) * (float) Math.Pow(1.0 - up, 2.0));
        return new ShadowCast(direction, length, (float) opacity);
    }

    // the brightest lights that reach the character, each throwing a shadow straight away from itself. A light low down
    // throws a long shadow; one held high over them throws a short one, longer the further away it is
    private IEnumerable<ShadowCast> Lights(ShadowSettings settings, MapEntity entity, CharacterImageState state, SceneSprite sprite, double frameHeight)
    {
        var night = mapDayNight.LightsLevel(LayerShows.AtNight);
        if (night <= 0) return [];

        var scale = gameDataService.ScaleFactor;
        var rows = mapGround.RowsPerLevel;
        var feet = new Vector2((float) ((sprite.X / scale) + (sprite.Width / 2.0)), (float) ((sprite.SortY ?? sprite.Y) / scale) - 1);
        var height = (float) (state.Footing?.Height ?? 0);
        var chest = (float) (frameHeight * Chest / rows);
        var tall = frameHeight * Tall;

        var casts = new List<(float Strength, ShadowCast Cast)>();
        foreach (var (light, carrier) in mapLights.Shining(gameStateService.Player))
        {
            if (carrier == entity || light.Intensity <= 0 || light.Opacity <= 0) continue;

            var away = feet - new Vector2(light.GroundX, light.GroundY);
            var distance = away.Length();
            if (distance < 4 || distance > light.Radius) continue;

            var shownAt = light.Heights is null ? feet : feet - new Vector2(0, chest * (float) rows);
            var reach = light.ReachAt(shownAt, height + chest);
            var strength = Math.Min(1f, light.Intensity * light.Opacity) * reach;
            if (strength <= 0.01f) continue;

            var above = light.Elevation * rows;
            var length = above > tall * 1.05
                ? distance / (float) (above - tall)
                : 0.5f + (distance / Math.Max(light.Radius, 1f));
            var direction = MathF.Atan2(away.Y, away.X) * 180f / MathF.PI;
            var opacity = (float) (settings.LightStrength * night) * strength;
            casts.Add((strength, new ShadowCast(direction, Math.Clamp(length, ShortestLight, LongestLight), opacity)));
        }

        return casts.OrderByDescending(x => x.Strength).Take(settings.MostLights).Select(x => x.Cast);
    }

    // the sun is up from the start of Dawn to the start of Night
    private (double Rise, double Set) SunHours()
    {
        var phases = timeOfDay.Settings.Phases;
        var rise = phases.FirstOrDefault(x => x.Phase == DayPhase.Dawn)?.StartHour ?? DefaultSunrise;
        var set = phases.FirstOrDefault(x => x.Phase == DayPhase.Night)?.StartHour ?? DefaultSunset;
        if (set <= rise) set += 24;
        return (rise, set);
    }

    // how far through from one hour to the other the hour is, 0 to 1, or null when it's outside them
    private static double? Span(double from, double to, double hour)
    {
        if (to <= from) return null;
        foreach (var h in (double[]) [hour, hour + 24, hour - 24])
        {
            if (h >= from && h <= to) return (h - from) / (to - from);
        }

        return null;
    }

    private static double SmoothStep(double from, double to, double x)
    {
        var t = Math.Clamp((x - from) / (to - from), 0.0, 1.0);
        return t * t * (3.0 - (2.0 * t));
    }

    #endregion
}
