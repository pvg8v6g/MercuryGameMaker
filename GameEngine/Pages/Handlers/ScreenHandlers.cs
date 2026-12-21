using Windows.Foundation;
using GameEngine.Models;
using GameEngine.Scenes;
using GameEngine.Services.GameState;
using GameEngine.Systems;
using GameLibrary.Enumerations;
using GameLibrary.Models.Actions;
using GameLibrary.Models.Media;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Media;

namespace GameEngine.Pages.Handlers;

/// <summary>
/// Entity Opacity: fades the entity (or the player) to the opacity over the time. The page doesn't wait for it.
/// </summary>
public class EntityOpacityHandler(IGameStateService gameStateService, MovementRouteSystem movementRouteSystem) : ActionHandler<EntityOpacityAction>
{
    protected override ActionResult Start(PageRun run, EntityOpacityAction action)
    {
        var entity = action.TargetsPlayer ? gameStateService.Player : gameStateService.Find(run, action.EntityId);
        if (entity is not null) movementRouteSystem.FadeTo(entity, action.Opacity, action.TranslateTime);
        return ActionResult.Done;
    }
}

/// <summary>
/// Screen Fade: fades the screen to black (out) or back to the map (in) over the time, the page waits for it.
/// </summary>
public class ScreenFadeHandler(IGameDataService gameDataService, ScreenFade screenFade) : ActionHandler<ScreenFadeAction>
{
    protected override ActionResult Start(PageRun run, ScreenFadeAction action)
    {
        screenFade.FadeTo(action.Fade == Fade.Out, gameDataService.Updates(action.FadeTime));
        return screenFade.IsFading ? ActionResult.Busy : ActionResult.Done;
    }

    protected override ActionResult Update(PageRun run, ScreenFadeAction action) => screenFade.IsFading ? ActionResult.Busy : ActionResult.Done;
}

/// <summary>
/// Scroll Map: slides the camera to the player, an entity (which it then follows) or a pixel of the map, centred on
/// it (where it stays). Scrolling back to the player hands the camera back to them. The page waits until the camera is there.
/// </summary>
public class ScrollMapHandler(IGameDataService gameDataService, IGameStateService gameStateService, GameCamera camera) : ActionHandler<ScrollMapAction>
{
    // map pixels a tile is drawn at, the camera slides this many unscaled pixels an update
    private const double SlidePixels = 4;

    protected override ActionResult Start(PageRun run, ScrollMapAction action)
    {
        var speed = SlidePixels * gameDataService.ScaleFactor;
        if (action.TargetPlayer && gameStateService.Player is { } player) camera.SlideTo(player, speed);
        else if (action.TargetEntityId is { } guid && gameStateService.MapEntities.FirstOrDefault(x => x.Entity.Guid == guid) is { } entity) camera.SlideTo(entity, speed);
        else
        {
            var scale = gameDataService.ScaleFactor;
            camera.SlideTo(new Point(action.TargetX * scale, action.TargetY * scale), speed);
        }

        return ActionResult.Busy;
    }

    protected override ActionResult Update(PageRun run, ScrollMapAction action) => camera.IsSliding ? ActionResult.Busy : ActionResult.Done;
}

/// <summary>
/// Play Media: the path is the media folder. BGM and BGS take over from the map's music or background sound until a
/// map with its own is entered, ME plays once over the music, anything else (SFX) plays as a sound effect.
/// </summary>
public class PlayMediaHandler(IAudioService audioService, MapAudio mapAudio) : ActionHandler<PlayMediaAction>
{
    protected override ActionResult Start(PageRun run, PlayMediaAction action)
    {
        if (string.IsNullOrEmpty(action.MediaName)) return ActionResult.Done;

        var track = new AudioFile { Name = action.MediaName, Path = action.Path, Volume = action.Volume, Pitch = action.Pitch };
        switch (action.Path?.Trim().ToUpperInvariant())
        {
            case "BGM":
                _ = mapAudio.PlayBgm(track);
                break;
            case "BGS":
                _ = mapAudio.PlayBgs(track);
                break;
            case "ME":
                _ = audioService.PlayMe(action.MediaName, action.Volume, action.Pitch);
                break;
            default:
                audioService.PlaySfx(action.MediaName, action.Volume, action.Pitch);
                break;
        }

        return ActionResult.Done;
    }
}

/// <summary>
/// Fade Media: fades out the music and background sound over the time. The page doesn't wait for it.
/// </summary>
public class FadeMediaHandler(MapAudio mapAudio) : ActionHandler<FadeMediaAction>
{
    protected override ActionResult Start(PageRun run, FadeMediaAction action)
    {
        mapAudio.FadeOut(Math.Max(0, action.FadeTime) / 1000.0);
        return ActionResult.Done;
    }
}

/// <summary>
/// Set Time: puts the clock at an hour or moves it forward, and can stop or start it. The tint and the lights fade to
/// the new time; with wait for completion the page holds until they have.
/// </summary>
public class TimeOfDayHandler(IGameDataService gameDataService, MapDayNight mapDayNight) : ActionHandler<TimeOfDayAction>
{
    protected override ActionResult Start(PageRun run, TimeOfDayAction action)
    {
        mapDayNight.Change(action.Hour + (action.Minute / 60.0), action.MoveForward, action.Clock, gameDataService.Updates(action.FadeTime));
        return action.WaitForCompletion && mapDayNight.IsChanging ? ActionResult.Busy : ActionResult.Done;
    }

    protected override ActionResult Update(PageRun run, TimeOfDayAction action) => mapDayNight.IsChanging ? ActionResult.Busy : ActionResult.Done;
}

/// <summary>
/// Set Water Level: moves one body of water's level over the fade time (on this map it eases while you watch, on another
/// map it's kept for when you get there). With wait for completion the page holds until this map's water has got there.
/// </summary>
public class WaterLevelHandler(IGameDataService gameDataService, IGameStateService gameStateService, MapWater mapWater) : ActionHandler<WaterLevelAction>
{
    protected override ActionResult Start(PageRun run, WaterLevelAction action)
    {
        if (string.IsNullOrEmpty(action.Body) || (action.MapId ?? gameStateService.ActiveMap?.Guid) is not { } map) return ActionResult.Done;

        mapWater.Change(map, action.Body, action.Level, gameDataService.Updates(action.FadeTime));
        return action.WaitForCompletion && mapWater.IsBodyChanging(action.Body) ? ActionResult.Busy : ActionResult.Done;
    }

    protected override ActionResult Update(PageRun run, WaterLevelAction action) => mapWater.IsBodyChanging(action.Body) ? ActionResult.Busy : ActionResult.Done;
}

/// <summary>
/// Set Prop Water: fills or empties the props that hold water carrying one name, over the fade time (on this map it eases
/// while you watch, on another map it's kept for when you get there). With wait for completion the page holds until
/// they're there.
/// </summary>
public class PropWaterHandler(IGameDataService gameDataService, IGameStateService gameStateService, MapPropWater mapPropWater) : ActionHandler<PropWaterAction>
{
    protected override ActionResult Start(PageRun run, PropWaterAction action)
    {
        if (string.IsNullOrWhiteSpace(action.PropName) || (action.MapId ?? gameStateService.ActiveMap?.Guid) is not { } map) return ActionResult.Done;

        mapPropWater.Change(map, action.PropName, action.Fill, gameDataService.Updates(action.FadeTime));
        return action.WaitForCompletion && mapPropWater.IsChanging(action.PropName) ? ActionResult.Busy : ActionResult.Done;
    }

    protected override ActionResult Update(PageRun run, PropWaterAction action) => mapPropWater.IsChanging(action.PropName) ? ActionResult.Busy : ActionResult.Done;
}

/// <summary>
/// Water Splash: a splash at an entity's feet (or the player's), for something falling or jumping in. Nothing happens
/// where it's dry.
/// </summary>
public class WaterSplashHandler(IGameDataService gameDataService, IGameStateService gameStateService, HitboxSystem hitboxSystem, MapWater mapWater)
    : ActionHandler<WaterSplashAction>
{
    protected override ActionResult Start(PageRun run, WaterSplashAction action)
    {
        var entity = action.TargetsPlayer ? gameStateService.Player : gameStateService.Find(run, action.EntityId);
        if (!mapWater.HasWater || entity is null || hitboxSystem.Main(entity) is not { } feet) return ActionResult.Done;

        var scale = gameDataService.ScaleFactor;
        mapWater.Splash((float) ((feet.X + (feet.Width / 2.0)) / scale), (float) ((feet.Y + (feet.Height / 2.0)) / scale), (float) action.Size);
        return ActionResult.Done;
    }
}

/// <summary>
/// Set Weather: changes the world's weather, the old fades out and the new fades in over the fade time. None clears
/// it. With wait for completion the page holds until the fade is done.
/// </summary>
public class WeatherHandler(IGameDataService gameDataService, MapWeather mapWeather) : ActionHandler<WeatherAction>
{
    protected override ActionResult Start(PageRun run, WeatherAction action)
    {
        var weather = action.Weather.Type == WeatherType.None ? null : action.Weather.Copy();
        mapWeather.Change(weather, gameDataService.Updates(action.FadeTime));
        return action.WaitForCompletion && mapWeather.IsChanging ? ActionResult.Busy : ActionResult.Done;
    }

    protected override ActionResult Update(PageRun run, WeatherAction action) => mapWeather.IsChanging ? ActionResult.Busy : ActionResult.Done;
}

/// <summary>
/// Set Light: lights or puts out the lights with a name (on this map they fade while you watch, on another map it's kept
/// for when you get there), or gives the leader a lantern or takes it away, and can change their colour. With wait for
/// completion the page holds until this map's fade is done.
/// </summary>
public class SetLightHandler(IGameDataService gameDataService, IGameStateService gameStateService, MapLights mapLights) : ActionHandler<SetLightAction>
{
    protected override ActionResult Start(PageRun run, SetLightAction action)
    {
        var color = action.ChangeColor ? action.Color : null;
        var updates = gameDataService.Updates(action.FadeTime);
        if (action.Target == LightTarget.Leader)
        {
            mapLights.ChangeLeader(action.Switch, action.LanternKind, color, updates);
        }
        else
        {
            if (string.IsNullOrEmpty(action.LightName) || (action.MapId ?? gameStateService.ActiveMap?.Guid) is not { } map) return ActionResult.Done;
            mapLights.Change(map, action.LightName, action.Switch, color, updates);
        }

        return action.WaitForCompletion && mapLights.IsChanging ? ActionResult.Busy : ActionResult.Done;
    }

    protected override ActionResult Update(PageRun run, SetLightAction action) => mapLights.IsChanging ? ActionResult.Busy : ActionResult.Done;
}
