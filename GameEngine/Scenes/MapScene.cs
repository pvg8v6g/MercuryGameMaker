using GameLibrary.Utilities;
using Windows.Foundation;
using GameEngine.Battle;
using GameEngine.Interface;
using GameEngine.Models;
using GameEngine.Models.Battle;
using GameEngine.Navigation;
using GameEngine.Pages;
using GameEngine.Services.GameState;
using GameEngine.Services.Input;
using GameEngine.Services.Party;
using GameEngine.Services.Talk;
using GameEngine.Systems;
using GameLibrary.Enumerations;
using GameLibrary.Models;
using GameLibrary.Models.GameMaps;
using GameLibrary.Models.Media;
using GameLibrary.Models.Areas;
using GameLibrary.Models.GameData;
using GameLibrary.Models.Modules;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Graphics;
using GameLibrary.Services.Json;
using GameLibrary.Services.Location;
using GameLibrary.Services.Media;
using MercuryLibrary.Enumerations;
using MercuryLibrary.ImageComponents;
using GameLibrary.Utilities.Collections;

namespace GameEngine.Scenes;

/// <summary>
/// A running map. Loading copies the map's entities so playing never changes the saved game,
/// every update runs the systems in order, moves the camera and renders the map images and characters.
/// The canvas updates on its own thread, so a load waits for the update in progress and the other way round.
/// </summary>
public class MapScene(
    IGameDataService gameDataService,
    IGameStateService gameStateService,
    IInputService inputService,
    IGraphicsService graphicsService,
    ILocationService locationService,
    IJsonService jsonService,
    IEnumerable<IEntitySystem> systems,
    HitboxSystem hitboxSystem,
    PlayerSpawner playerSpawner,
    MapAudio mapAudio,
    DebugOverlay debugOverlay,
    PageRunner pageRunner,
    NavigationService navigationService,
    BalloonSystem balloonSystem,
    AnimationSystem animationSystem,
    GameCamera camera,
    ScreenFade screenFade,
    MapWeather mapWeather,
    MapWater mapWater,
    MapGround mapGround,
    MapPropWater mapPropWater,
    MapDayNight mapDayNight,
    MapLights mapLights,
    MapCharacterShadows characterShadows,
    PartyService partyService,
    BattleSpawner battleSpawner,
    ScreenLayers screenLayers,
    BattleRunner battleRunner,
    PartyStates partyStates,
    BattleDrops battleDrops,
    ItemPopups itemPopups,
    MapShadow mapShadow,
    TalkBoardService talkBoardService,
    TalkBalloons talkBalloons,
    TalkMenu talkMenu,
    TalkCheck talkCheck,
    SkitService skitService,
    IAudioService audioService,
    Renderer renderer)
{
    #region Constants

    // updates the screen takes to fade out, and again to fade back in (15 is a quarter second)
    private const int FadeUpdates = 15;

    #endregion

    #region Fields

    private readonly Lock _lock = new();
    private readonly IEntitySystem[] _systems = [.. systems];
    private readonly List<SceneSprite> _mapImages = [];
    private readonly List<EnvironmentAnimation> _environments = [];
    private readonly List<PropAnimation> _propAnimations = [];
    private readonly LightFlicker _flicker = new();

    // changing maps: fade out, load the map while the screen is black, fade back in
    private TransferPhase _phase;
    private EdgeTransfer? _transfer;
    private int _fadeTimer;
    private bool _followsLeader;

    // a battle starts loading once the screen is black, like a map change
    private bool _battleWaitingForFade;
    private bool _loadBattle;

    // a battle takes the screen away with its transition instead of the fade, over this many updates
    private ScreenTransition? _transition;
    private int _fadeOutUpdates = FadeUpdates;
    private bool _ambushed;

    // the transition's own length (its animation), and its second beat: the update it's reached on, how many updates it
    // holds still there, and the sound that plays as it carries on (null once played or when there isn't one)
    private int _transitionUpdates = FadeUpdates;
    private float? _beat;
    private int _beatUpdate;
    private int _pauseUpdates;
    private AudioFile? _secondSound;

    #endregion

    #region Properties

    public GameCamera Camera => camera;

    // what the canvas draws
    public Renderer Renderer => renderer;

    public DebugOverlay DebugOverlay => debugOverlay;

    // the map's audio fades along with the screen
    private double FadeSeconds => FadeUpdates * gameDataService.FrameRate / 1000.0;

    #endregion

    #region Load

    // the party leader appears on the spawn tile, or exactly at a spot (unscaled map pixels) when one is given, or
    // with the top left of its feet on a pixel (a page's transfer).
    // A battle also brings its fighters (the rest of the party and the enemies) and everyone's battle walking speed
    public async Task Load(GameMap map, SpawnPoint spawn, Point? at = null, IReadOnlyList<Entity>? fighters = null, int? battleSpeed = null, Point? feet = null)
    {
        lock (_lock) gameStateService.IsTransferring = true;
        RememberPlaces();
        FollowLeader();

        // the map's own entities, less those a page sent away or put somewhere else, then those a page sent here
        var visitors = gameStateService.VisitingEntities.GetValueOrDefault(map.Guid) ?? [];
        var entities = map.Entities
            .Where(x => !gameStateService.DepartedEntities.Contains((map.Guid, x.Guid)) && visitors.All(visitor => visitor.Entity.Guid != x.Guid))
            .Select(x => new MapEntity(jsonService.Copy(x)!))
            .ToList();
        foreach (var entity in entities) await StandOnPlacedTiles(entity);
        foreach (var visitor in visitors) entities.Add(await Arrive(visitor));
        var battleBodies = fighters?.Select(x => new MapEntity(x)).ToList() ?? [];
        entities.AddRange(battleBodies);
        foreach (var entity in entities) ScalePositions(entity);
        foreach (var entity in entities) PutBack(map, entity);
        var player = await playerSpawner.Create(spawn, at, feet) is { } leader ? new MapEntity(leader) : null;
        if (player is not null)
        {
            ScalePositions(player);
            entities.Add(player);
        }

        // in battle everyone walks one slower than the player does on the story maps
        if (battleSpeed is { } speed)
        {
            foreach (var body in battleBodies.Append(player).OfType<MapEntity>()) SetSpeed(body, speed);
        }

        // back from a battle: the player walks at exactly the speed saved when it started
        var endedBattle = gameStateService.Battle is { IsEnding: true } ended ? ended : null;
        if (endedBattle is not null && player is not null) SetSpeed(player, endedBattle.StorySpeed);

        var mapImages = await LoadMapImages(map);
        await mapShadow.Load(map);
        var heights = await WaterBuilder.LoadHeights(locationService.GraphicsDirectory!, map.Id);
        var (propSprites, footprints, propAnimations, waterProps, propLights) = await LoadProps(map, heights);
        mapImages.AddRange(propSprites);
        var environments = await LoadEnvironments(map);
        foreach (var system in _systems) await system.Load(entities);

        // the balloon sheet loads with the map so the first balloon shows straight away
        var preload = mapImages.Concat(environments.SelectMany(x => x.Frames)).Select(x => x.Picture.ImagePath)
            .Concat(environments.Select(x => x.MaskPath).OfType<string>());
        if (balloonSystem.SheetPath is { } balloons) preload = preload.Append(balloons);
        preload = preload.Concat(animationSystem.SheetPaths(entities)).Concat(itemPopups.SheetPaths(entities));

        // a battle map also gets the sheets its enemies' drops are drawn from
        if (gameStateService.Battle is not null) preload = preload.Concat(battleDrops.SheetPaths());
        renderer.Preload(preload);
        mapImages.AddRange(LoadHeatHazes(map));

        // the water in the map's water areas (one for each look they have), drawn from code above the underlayment and
        // under the ground, or over the ground filling its river beds when the map has heights
        var mapPixelWidth = map.Width * gameDataService.GridSize;
        var mapPixelHeight = map.Height * gameDataService.GridSize;
        var waters = WaterBuilder.Create(map, mapPixelWidth, mapPixelHeight, gameDataService.ScaleFactor, heights);
        mapImages.AddRange(waters.Select(x => new SceneSprite(x.Water)));

        // on a map with heights the ground art hides whoever stands behind it, just after the ground is drawn
        if (MapDepth.Create(heights, gameDataService.GameSettings.RowsPerLevel, gameDataService.ScaleFactor) is { } depth) mapImages.Add(new SceneSprite(depth));

        // waterfalls pour down over the ground into the water, their mist billowing up over the characters
        var scale = gameDataService.ScaleFactor;
        foreach (var (area, falls) in WaterBuilder.CreateFalls(map, waters, scale))
        {
            mapImages.Add(new SceneSprite(falls) { X = area.OffsetX * scale, Y = area.OffsetY * scale });
            if (area.ShowMist) mapImages.Add(new SceneSprite(falls.Mist) { PlacesItself = true });
        }

        // the lights placed on the map and the ones its props carry, drawn from code; on a map with heights they stop at walls
        var lights = map.Lights.Select(x => (Point: LightBuilder.Create(x, heights, gameDataService.GameSettings.RowsPerLevel, scale), Light: x, x.Name))
            .Concat(propLights).ToList();

        lock (_lock)
        {
            gameStateService.ActiveMap = map;
            gameStateService.Player = player;
            if (endedBattle is not null)
            {
                gameStateService.Battle = null;

                // a lost fight set to Retry starts again once the map has faded in, the page that began it is still waiting
                if (endedBattle.Retry) gameStateService.BattleRequest = endedBattle.Request with { Toucher = null, Touched = false };
            }
            gameStateService.MapEntities.Clear();
            gameStateService.MapEntities.AddRange(entities);
            gameStateService.MapAreas.Clear();
            gameStateService.MapAreas.AddRange(map.Areas);
            gameStateService.MapAreas.AddRange(footprints);
            if (TerrainArea.For(map) is { } terrain) gameStateService.MapAreas.Add(terrain);

            pageRunner.Clear();
            itemPopups.Clear();
            talkBoardService.MapChanged();

            // a spawn or an edge transfer onto a raised platform starts the player on the platform's level
            if (player is not null) hitboxSystem.StandOnSurface(player);
            _mapImages.Clear();
            _mapImages.AddRange(mapImages);
            _flicker.Set(mapImages.Where(x => FlickeringPaths(map).Contains(x.Picture.ImagePath)).Select(x => x.Picture));
            _environments.Clear();
            _environments.AddRange(environments);
            _propAnimations.Clear();
            _propAnimations.AddRange(propAnimations);
            Camera.Follow(null);
            mapWeather.Enter(map);
            mapWater.Enter(map, waters);
            mapGround.Enter(heights);
            mapPropWater.Enter(map.Guid, waterProps);
            mapDayNight.Enter(map, TimedLayers(map, mapImages, environments));
            mapLights.Enter(map.Guid, lights);
            characterShadows.Enter(map);

            // a transfer stays paused until the new map has faded in, the first map of the game starts straight away
            if (_phase == TransferPhase.Loading) _phase = TransferPhase.FadingIn;
            else gameStateService.IsTransferring = false;
        }

        // not waited for, the map never holds up on a track loading
        _ = mapAudio.Play(map, FadeSeconds, IsBattleMap(map), gameStateService.Battle?.Request.Troop.Bgm);
    }

    // the map is the battle map of the fight being started, whose music is the troop's and never its own
    private bool IsBattleMap(GameMap map)
    {
        return gameStateService.Battle is { IsEnding: false } battle && battle.Request.BattleMap.Guid == map.Guid;
    }

    // every walking speed on the entity's pages, so whichever page is active walks at it
    private static void SetSpeed(MapEntity entity, int speed)
    {
        foreach (var movement in entity.Entity.Pages.SelectMany(x => x.Modules).OfType<MovementModule>()) movement.Speed = speed;
    }

    // the player's sprite follows whoever leads the party, listened to once
    private void FollowLeader()
    {
        if (_followsLeader) return;

        _followsLeader = true;
        partyService.LeaderChanged += (_, _) => playerSpawner.Refresh(gameStateService.Player);
    }

    // the editor is the source of truth: it saves where an entity was placed (the top left of its tile) and draws its
    // picture standing on that tile, centred across it with its bottom on the tile's bottom (a door or a tall character
    // reaches up over the tile above). The game draws a picture from its top left, so each page's position becomes
    // that same spot for the page's own picture, and an entity shows up in the game exactly where it was placed
    private async Task StandOnPlacedTiles(MapEntity entity)
    {
        foreach (var page in entity.Entity.Pages)
        {
            if (page.Modules.OfType<PositionModule>().FirstOrDefault() is not { } position) continue;

            var image = page.Modules.OfType<CharacterImageModule>().FirstOrDefault();
            var (x, y) = await playerSpawner.StandAt(image?.ImageName, position.X, position.Y);
            position.X = x;
            position.Y = y;
        }
    }

    // an entity a page sent to this map, its feet on the pixel it was sent to (unscaled, the scene scales it)
    private async Task<MapEntity> Arrive(VisitingEntity visitor)
    {
        var entity = jsonService.Copy(visitor.Entity)!;
        foreach (var page in entity.Pages)
        {
            if (page.Modules.OfType<PositionModule>().FirstOrDefault() is not { } position) continue;

            // the saved direction's row says which character on the sheet it is, only the way it faces changes
            if (visitor.Direction is not Direction.None) position.Direction = (Direction) ((int) position.Direction / 4 * 4 + (int) visitor.Direction);
            await playerSpawner.PlaceFeet(page, visitor.X, visitor.Y);
        }

        return new MapEntity(entity);
    }

    // the map being left: each entity whose page remembers its position keeps where it stands, the others forget
    private void RememberPlaces()
    {
        if (gameStateService.ActiveMap is not { } left) return;

        foreach (var entity in gameStateService.MapEntities.Where(x => x != gameStateService.Player))
        {
            var key = (left.Guid, entity.Entity.Guid);
            if (entity is { IsErased: false, ActivePage.RemembersPosition: true } && entity.GetModule<PositionModule>() is { } position)
            {
                gameStateService.EntityPlaces[key] = new EntityPlace(position.X, position.Y, position.Z, position.SortZ, position.Direction);
            }
            else gameStateService.EntityPlaces.Remove(key);
        }
    }

    // the page isn't picked until the first update, so every page that remembers gets the place, the active one uses it
    private void PutBack(GameMap map, MapEntity entity)
    {
        if (!gameStateService.EntityPlaces.TryGetValue((map.Guid, entity.Entity.Guid), out var place)) return;

        foreach (var position in entity.Entity.Pages.Where(x => x.RemembersPosition).SelectMany(x => x.Modules).OfType<PositionModule>())
        {
            position.X = place.X;
            position.Y = place.Y;
            position.Z = place.Z;
            position.SortZ = place.SortZ;
            position.Direction = place.Direction;
        }
    }

    // the editor saves positions in unscaled map pixels, the game plays in scaled ones
    private void ScalePositions(MapEntity entity)
    {
        foreach (var position in entity.Entity.Pages.SelectMany(x => x.Modules).OfType<PositionModule>())
        {
            position.X *= gameDataService.ScaleFactor;
            position.Y *= gameDataService.ScaleFactor;
        }
    }

    // the props placed on the map: each one sorts with the characters by its base (where it meets the ground), and its
    // footprint becomes collision like an area painted in the editor. A flat prop is drawn under everyone, an underwater
    // prop on the underlayment under the ground and the water (on a map with heights, on the ground's river bed under the
    // water). An animated prop plays its strip of frames in a loop, and a prop that holds water shows it inside its picture
    private async Task<(List<SceneSprite> sprites, List<MapArea> footprints, List<PropAnimation> animations, List<WaterProp> waterProps,
        List<(PointLight Point, MapLight Light, string? Name)> lights)> LoadProps(GameMap map, SceneHeights? heights)
    {
        var scale = gameDataService.ScaleFactor;
        var folder = Path.Combine(locationService.GraphicsDirectory!, "Props");
        var underlaymentZ = heights is not null
            ? WaterBuilder.UnderwaterPropZ
            : (int) (map.LayerOptions.FirstOrDefault(x => x.Type == MapLayerType.Underlayment)?.Z ?? MapLayer.Defaults(MapLayerType.Underlayment).Z);
        var sprites = new List<SceneSprite>();
        var footprints = new List<MapArea>();
        var animations = new List<PropAnimation>();
        var waterProps = new List<WaterProp>();
        var lights = new List<(PointLight Point, MapLight Light, string? Name)>();
        var rowsPerLevel = gameDataService.GameSettings.RowsPerLevel;
        foreach (var placed in map.Props)
        {
            if (gameDataService.Props.ById(placed.PropGuid) is not { ImageName: { } imageName } prop) continue;

            var path = Path.Combine(folder, imageName);
            if (!File.Exists(path)) continue;

            // the base point is the bottom middle of the picture (of one frame), everything below is unscaled map pixels
            var frames = prop.FrameCount();
            var (stripWidth, height) = await graphicsService.GetImageDimensions(path);
            var width = Math.Floor(stripWidth / frames);
            var left = placed.X - width / 2.0;
            var top = placed.Y - height;
            var level = placed.Level ?? SurfaceLevel(map, placed.X, placed.Y);
            var picture = new PictureBox
            {
                // a flipped prop draws a mirrored copy of the picture, same size, so it stays where it was placed
                ImagePath = await graphicsService.GetPropImagePath(path, placed.Flip, prop.BuryDepth, prop.BuryFeather, frames),
                Z = prop.Underwater ? underlaymentZ : 0,
                ScaleX = (float) scale,
                ScaleY = (float) scale
            };

            // a trough or basin draws its water inside the picture, lined up with it (mirrored and buried the same way)
            var held = prop.Water == PropWater.HoldsWater ? PropWaterData.Load(folder, imageName) : null;
            if (held is not null)
            {
                picture.HeldWaterPath = await graphicsService.GetPropDataPath(held.ImagePath, placed.Flip, prop.BuryDepth, frames);
                picture.HeldWaterLevel = held.LevelFor(placed.WaterFill ?? prop.WaterFill);
                picture.HeldWaterStyle = WaterBuilder.Style(prop.WaterStyle);
            }

            // on a map with heights the prop stands on the ground at its base like a character, so the art in front hides it.
            // Underwater props lie under the water, which is never hidden
            if (heights is not null && !prop.Underwater)
            {
                var rows = gameDataService.GameSettings.RowsPerLevel;
                var standing = MapDepth.Start(heights, (float) placed.X, (float) placed.Y - 1, level, rows);
                picture.GroundRow = MapDepth.GroundRow((float) placed.Y - 1, standing, rows);
            }

            var sprite = new SceneSprite(picture)
            {
                X = left * scale,
                Y = top * scale,
                Width = width,
                Height = height,

                // underwater props sort among themselves after the underlayment picture (which has none)
                SortY = prop.Flat && !prop.Underwater ? null : (placed.Y + prop.SortOffset) * scale
            };
            sprites.Add(sprite);

            // props that hold, stand in or float on water are kept up to date with it while the map is up
            if (held is not null || (prop.Water is PropWater.StandsInWater or PropWater.Floats && !prop.Underwater))
            {
                var waterProp = new WaterProp(sprite, held is not null ? PropWater.HoldsWater : prop.Water)
                {
                    Name = placed.Name,
                    Held = held,
                    BaseX = placed.X,
                    BaseY = placed.Y,
                    Level = level,
                    PlacedX = sprite.X,
                    PlacedY = sprite.Y,
                    Draft = prop.WaterDraft
                };
                waterProp.SetFill(placed.WaterFill ?? prop.WaterFill);
                waterProps.Add(waterProp);
            }
            if (frames > 1)
            {
                var frameTime = Math.Max(1, prop.FrameTime);
                var animation = new PropAnimation(picture, frames, width, height, frameTime, Random.Shared.NextDouble() * frames * frameTime);
                animation.Start();
                animations.Add(animation);
            }

            // a torch or lamp post lights itself wherever it stands; Set Light finds them by the placed prop's name
            foreach (var light in prop.Lights)
            {
                lights.Add((LightBuilder.Create(light, placed.X, placed.Y, width, height, placed.Flip, heights, rowsPerLevel, scale), light, placed.Name));
            }

            foreach (var area in prop.Footprint)
            {
                var offsetX = placed.Flip ? width - area.OffsetX - area.Width : area.OffsetX;
                footprints.Add(new MapArea
                {
                    AreaType = MapAreaType.Collision,
                    OffsetX = (int) Math.Round(left + offsetX),
                    OffsetY = (int) Math.Round(top + area.OffsetY),
                    Width = area.Width,
                    Height = area.Height,
                    Level = level
                });
            }
        }

        return (sprites, footprints, animations, waterProps, lights);
    }

    private static int SurfaceLevel(GameMap map, double x, double y) => MapDepth.SurfaceLevel(map.Areas, x, y);

    // heat haze areas shimmer just over the ground layer: the ground bends, the props and characters on it don't
    private IEnumerable<SceneSprite> LoadHeatHazes(GameMap map)
    {
        var scale = gameDataService.ScaleFactor;
        var groundZ = (int) (map.LayerOptions.FirstOrDefault(x => x.Type == MapLayerType.Ground)?.Z ?? MapLayer.Defaults(MapLayerType.Ground).Z);
        foreach (var area in map.Areas.Where(x => x.AreaType == MapAreaType.HeatHaze && x.Width > 0 && x.Height > 0))
        {
            var haze = new HeatHaze
            {
                Z = groundZ,
                Width = (float) (area.Width * scale),
                Height = (float) (area.Height * scale),
                Strength = (float) (area.HazeStrength * scale),
                Scale = (float) (area.HazeRippleSize * scale),
                Speed = (float) (area.HazeSpeed * scale),
                Feather = (float) (Math.Min(16.0, Math.Min(area.Width, area.Height) / 4.0) * scale),
                Clip = WaterBuilder.Clip(area, scale)
            };

            // no picture to size, it goes exactly where the area is. Sorted after the ground on the ground's z
            yield return new SceneSprite(haze)
            {
                X = area.OffsetX * scale,
                Y = area.OffsetY * scale,
                SortY = double.MaxValue
            };
        }
    }

    // every layer and environment picture with when it shows, for day and night
    private IEnumerable<(PictureBox Picture, LayerShows Shows, bool Flickers)> TimedLayers(GameMap map, IEnumerable<SceneSprite> mapImages,
        IEnumerable<EnvironmentAnimation> environments)
    {
        var flickering = FlickeringPaths(map);
        var shows = map.LayerOptions.DistinctBy(x => x.Type).ToDictionary(x => x.ImagePath(locationService.GraphicsDirectory!, map.Id), x => x.Shows);
        foreach (var image in mapImages)
        {
            if (shows.TryGetValue(image.Picture.ImagePath, out var when)) yield return (image.Picture, when, flickering.Contains(image.Picture.ImagePath));
        }

        foreach (var environment in environments)
        {
            foreach (var picture in environment.Pictures) yield return (picture, environment.Shows, false);
        }
    }

    // the image paths of the map's layers that flicker (the Light layer)
    private HashSet<string> FlickeringPaths(GameMap map)
    {
        return Enum.GetValues<MapLayerType>()
            .Where(type => MapLayer.Defaults(type).Flickers)
            .Select(type => new MapLayer(type).ImagePath(locationService.GraphicsDirectory!, map.Id))
            .ToHashSet();
    }

    // a layer is drawn when its image exists for the map id, the map's layer options change its defaults
    private async Task<List<SceneSprite>> LoadMapImages(GameMap map)
    {
        var scale = (float) gameDataService.ScaleFactor;
        var images = new List<SceneSprite>();
        foreach (var type in Enum.GetValues<MapLayerType>())
        {
            var path = new MapLayer(type).ImagePath(locationService.GraphicsDirectory!, map.Id);
            if (!File.Exists(path)) continue;

            var defaults = MapLayer.Defaults(type);
            var option = map.LayerOptions.FirstOrDefault(x => x.Type == type);
            var (width, height) = await graphicsService.GetImageDimensions(path);
            images.Add(new SceneSprite(new PictureBox
            {
                ImagePath = path,
                Z = (int) (option?.Z ?? defaults.Z),
                Opacity = (float) (option?.Opacity ?? defaults.Opacity),
                BlendMode = option is null ? defaults.MapBlendMode : option.MapBlendMode,
                IsLight = defaults.IsLight,
                ScaleX = scale,
                ScaleY = scale
            })
            {
                Width = width,
                Height = height
            });
        }

        return images;
    }

    // every frame of every environment the map turned on, each frame tiled until it covers the map
    private async Task<List<EnvironmentAnimation>> LoadEnvironments(GameMap map)
    {
        var scale = gameDataService.ScaleFactor;
        var mapWidth = map.Width * gameDataService.GridSize * scale;
        var mapHeight = map.Height * gameDataService.GridSize * scale;
        var animations = new List<EnvironmentAnimation>();
        foreach (var environment in map.Environments)
        {
            var paths = environment.FramePaths(locationService.GraphicsDirectory!);
            if (paths.Length == 0) continue;

            var (width, height) = await graphicsService.GetImageDimensions(paths[0]);
            if (width <= 0 || height <= 0) continue;

            // a map can keep an environment to part of itself (foam along its shore) with a mask the size of its ground
            var mask = environment.MaskPath(locationService.GraphicsDirectory!, map.Id);
            var frames = paths.Select(path => Tiles(environment, path, width, height, mask)).ToArray();
            animations.Add(new EnvironmentAnimation(frames, environment.Shows, mask));
        }

        return animations;

        SceneSprite[] Tiles(MapEnvironment environment, string path, double width, double height, string? mask)
        {
            var tiles = new List<SceneSprite>();
            for (var y = 0.0; y < mapHeight; y += height * scale)
            {
                for (var x = 0.0; x < mapWidth; x += width * scale)
                {
                    tiles.Add(new SceneSprite(new PictureBox
                    {
                        ImagePath = path,
                        Z = (int) environment.Z,
                        Opacity = (float) environment.Opacity,
                        BlendMode = environment.MapBlendMode,
                        ScaleX = (float) scale,
                        ScaleY = (float) scale,
                        // the part of the map this tile covers, in the mask's own (unscaled) pixels
                        MaskPath = mask,
                        MaskViewport = mask is null ? null : new Rect(x / scale, y / scale, width, height)
                    })
                    {
                        X = x,
                        Y = y,
                        Width = width,
                        Height = height
                    });
                }
            }

            return [.. tiles];
        }
    }

    #endregion

    #region Update

    // while transferring the map is paused: it is still drawn, but only the systems that draw it run
    public void Update()
    {
        EdgeTransfer? transfer;
        lock (_lock)
        {
            transfer = UpdateFade();
            if (gameStateService.ActiveMap is { } map) UpdateMap(map, gameStateService.IsTransferring || screenLayers.IsPaused || skitService.IsPlaying);
        }

        // loaded outside the lock, the load takes the lock itself once the map is ready
        if (transfer is not null) _ = Transfer(transfer);
        if (_loadBattle)
        {
            _loadBattle = false;
            _ = EnterBattle();
        }
    }

    private void UpdateMap(GameMap map, bool paused)
    {
        // a won battle's Victory banner freezes the map: nobody moves and no page runs, but the fight carries on to
        // its victory screen and the banner plays
        var frozen = gameStateService.IsFrozen;
        gameStateService.PlayTime += TimeSpan.FromMilliseconds(gameDataService.FrameRate);

        navigationService.NewUpdate();
        foreach (var system in _systems.Where(x => !(paused || frozen) || x.RunsWhilePaused))
        {
            foreach (var entity in gameStateService.MapEntities) system.Update(entity);
        }

        gameStateService.Player ??= gameStateService.MapEntities.FirstOrDefault(x => x.HasModule<InputModule>());

        // pages start after the systems picked the active pages and movement found what was touched, then the fight
        if (!paused)
        {
            if (!frozen)
            {
                pageRunner.Update();
                itemPopups.Update();

                // party members at camp show a balloon when they have something new; T opens the talk menu, and in a
                // test play F2 opens the Talk Check
                talkBalloons.Update();
                talkMenu.TryOpen();
                talkCheck.TryOpen();
            }

            battleRunner.Update();

            // the party's states keep their clock on the story map (a fight keeps it for the fighters in it)
            if (gameStateService.Battle is null) partyStates.Tick();
        }

        // skits are offered while the player is free, and a playing one runs on while the field stands still for it
        if (!frozen) skitService.Update(paused);
        UpdateCamera(map);
        if (!paused) animationSystem.UpdateScreen(Camera);
        mapWeather.Update(Camera);

        // the clock runs while the player is free on a story map: not in menus, cutscenes or a fight
        mapDayNight.Update(!paused && !frozen && gameStateService.Battle is null && !gameStateService.IsPlayerBusy);
        mapLights.Update(gameStateService.MapEntities, gameStateService.Player);
        screenLayers.Update(Camera);
        if (!paused)
        {
            foreach (var environment in _environments) environment.Update();
            mapWater.Update();
            foreach (var prop in _propAnimations) prop.Update(gameDataService.FrameRate);
            mapPropWater.Update(gameDataService.FrameRate);
        }

        // firelight keeps moving even while the map is paused
        _flicker.Update(mapDayNight.Level);

        renderer.Render(_mapImages.Concat(_environments.SelectMany(x => x.Current)).Concat(CharacterSprites()).Concat(mapDayNight.Sprites()).Concat(mapLights.Sprites()).Concat(characterShadows.Sprites()).Concat(mapWeather.Sprites()).Concat(mapWater.Sprites()).Concat(mapPropWater.Sprites()).Concat(animationSystem.Sprites(gameStateService.MapEntities)).Concat(battleDrops.Sprites).Concat(itemPopups.Sprites).Concat(BalloonSprites()), Camera);
        debugOverlay.Update(map, Camera);
        if (paused) return;

        if (inputService.Lag > 0) inputService.Lag--;

        // Initiate Battle asked for a fight: the map pauses and fades out, the battle loads on black
        if (gameStateService.BattleRequest is { } request)
        {
            StartBattle(request);
            return;
        }


        // the map pauses (enemies, arrows, the player) for the whole transfer: fade out, load, fade in
        if (gameStateService.EdgeTransfer is not { } requested) return;
        gameStateService.EdgeTransfer = null;
        gameStateService.IsTransferring = true;
        _transfer = requested;
        _phase = TransferPhase.FadingOut;
        _fadeTimer = 0;
        mapAudio.Leave(requested.Map, FadeSeconds);
    }

    // moves the fades along (the map change's and a page's screen fade, the darker one shows), gives back the
    // transfer to load once the screen is fully black
    private EdgeTransfer? UpdateFade()
    {
        screenFade.Update();
        EdgeTransfer? transfer = null;
        switch (_phase)
        {
            case TransferPhase.FadingOut:
                ++_fadeTimer;
                UpdateTransition();
                if (_fadeTimer < _fadeOutUpdates) break;

                transfer = _transfer;
                _transfer = null;
                _loadBattle = _battleWaitingForFade;
                _battleWaitingForFade = false;
                _phase = TransferPhase.Loading;

                // the transition has left the screen black, the black fade takes over and fades the new map in
                _fadeTimer = FadeUpdates;
                _fadeOutUpdates = FadeUpdates;
                _transition = null;
                renderer.SetTransition(null);
                break;

            // the new map is drawn paused while it fades in, then everything carries on
            case TransferPhase.FadingIn:
                if (--_fadeTimer > 0) break;

                _phase = TransferPhase.None;
                gameStateService.IsTransferring = false;
                break;
        }

        // while a battle transition plays it does the darkening itself
        var transferFade = _phase == TransferPhase.None || _transition is not null ? 0.0 : (double) _fadeTimer / FadeUpdates;
        renderer.SetFade(Math.Max(transferFade, screenFade.Level));
        return transfer;
    }

    // a map that fails to load fades back in on the map the player was on instead of freezing the game
    private async Task Transfer(EdgeTransfer transfer)
    {
        try
        {
            if (transfer.AtFeet) await Load(transfer.Map, new SpawnPoint { Direction = transfer.Direction }, feet: new Point(transfer.X, transfer.Y));
            else await Load(transfer.Map, new SpawnPoint { Direction = transfer.Direction }, new Point(transfer.X, transfer.Y));
        }
        catch
        {
            lock (_lock) _phase = TransferPhase.FadingIn;

            // the map's audio already started fading out, it comes back with the map
            if (gameStateService.ActiveMap is { } map) _ = mapAudio.Play(map, FadeSeconds);
        }
    }

    // remembers exactly where the player stands and how fast they walk, so the battle can put both back afterwards
    private void StartBattle(BattleRequest request)
    {
        gameStateService.BattleRequest = null;
        if (gameStateService.ActiveMap is not { } here) return;

        var scale = gameDataService.ScaleFactor;
        var position = gameStateService.Player?.GetModule<PositionModule>();
        var speed = gameStateService.Player?.GetModule<MovementModule>()?.Speed ?? new MovementModule().Speed;
        var facing = position is null ? Direction.Down : (Direction) ((int) position.Direction % 4);
        gameStateService.Battle = new ActiveBattle(request, here, (position?.X ?? 0) / scale, (position?.Y ?? 0) / scale, facing, speed);

        gameStateService.IsTransferring = true;
        _battleWaitingForFade = true;
        _phase = TransferPhase.FadingOut;
        _fadeTimer = 0;
        StartTransition(request);
        mapAudio.Leave(request.BattleMap, _fadeOutUpdates * gameDataService.FrameRate / 1000.0, true, request.Troop.Bgm);
    }

    // the troop's transition, or the game's, from where the player and the entity that started the fight touched. Red
    // when that entity caught the party from behind
    private void StartTransition(BattleRequest request)
    {
        var settings = gameDataService.GameSettings;
        var player = gameStateService.Player;
        var playerCentre = player is null ? null : Center(player);
        var toucherCentre = request.Toucher is { } toucher && toucher != player ? Center(toucher) : null;

        var contact = new Point(gameDataService.GameWidth / 2.0 + Camera.X, gameDataService.GameHeight / 2.0 + Camera.Y);
        if (playerCentre is { } from) contact = toucherCentre is { } to ? new Point((from.X + to.X) / 2.0, (from.Y + to.Y) / 2.0) : from;

        var ambushed = request.Touched && settings.AmbushTint && playerCentre is { } at && toucherCentre is { } enemy &&
                       IsBehind(player!.GetModule<PositionModule>()?.Direction ?? Direction.Down, at, enemy);

        var style = request.Troop.Transition ?? settings.BattleTransition;
        var sounds = settings.SoundsOf(style);
        _transitionUpdates = Math.Max(1, settings.BattleTransitionLength);
        _beat = BattleTransitionSounds.BeatOf(style);
        _beatUpdate = _beat is { } beat ? (int) Math.Round(beat * _transitionUpdates) : 0;
        _pauseUpdates = _beat is null || sounds is null || gameDataService.FrameRate <= 0 ? 0 : (int) Math.Round(sounds.Pause / gameDataService.FrameRate);
        _secondSound = _beat is null ? null : sounds?.SecondSound;
        _fadeOutUpdates = _transitionUpdates + _pauseUpdates;
        PlaySound(sounds?.Sound);

        _transition = new ScreenTransition
        {
            Style = StyleOf(style),
            X = (int) Math.Round(contact.X - Camera.X),
            Y = (int) Math.Round(contact.Y - Camera.Y),
            Seed = Random.Shared.Next(),
            TintColor = Windows.UI.Color.FromArgb(255, 255, 40, 30),
            TintStrength = 0.0f
        };
        _ambushed = ambushed;
        renderer.SetTransition(_transition);
    }

    // moves the battle transition along with the fade timer, an ambush turns red over its first fifth. A transition with
    // a second beat holds still on it for the pause, then plays its second sound and carries on
    private void UpdateTransition()
    {
        if (_transition is null) return;

        float progress;
        if (_beat is not { } beat || _fadeTimer < _beatUpdate) progress = (float) _fadeTimer / _transitionUpdates;
        else if (_fadeTimer < _beatUpdate + _pauseUpdates) progress = beat;
        else
        {
            progress = (float) (_fadeTimer - _pauseUpdates) / _transitionUpdates;
            PlaySound(_secondSound);
            _secondSound = null;
        }

        _transition.Progress = Math.Min(1.0f, progress);
        if (_ambushed) _transition.TintStrength = Math.Min(1.0f, _transition.Progress / 0.2f) * 0.85f;
    }

    private void PlaySound(AudioFile? sound)
    {
        if (sound is { Name: { Length: > 0 } name }) audioService.PlaySfx(name, sound.Volume, sound.Pitch);
    }

    // the entity at "other" is behind someone facing that way: more behind them than to the side
    private static bool IsBehind(Direction facing, Point at, Point other)
    {
        var (x, y) = ((int) facing % 4) switch
        {
            (int) Direction.Left => (-1.0, 0.0),
            (int) Direction.Right => (1.0, 0.0),
            (int) Direction.Up => (0.0, -1.0),
            _ => (0.0, 1.0)
        };
        var dx = other.X - at.X;
        var dy = other.Y - at.Y;
        var length = Math.Sqrt((dx * dx) + (dy * dy));
        return length > 0 && ((dx * x) + (dy * y)) / length < -0.35;
    }

    private static TransitionStyle StyleOf(BattleTransition transition) => transition switch
    {
        BattleTransition.Shatter => TransitionStyle.Shatter,
        BattleTransition.SunFlare => TransitionStyle.SunFlare,
        BattleTransition.Swirl => TransitionStyle.Swirl,
        BattleTransition.Mosaic => TransitionStyle.Mosaic,
        BattleTransition.ZoomBlur => TransitionStyle.ZoomBlur,
        BattleTransition.Slash => TransitionStyle.Slash,
        BattleTransition.InkBleed => TransitionStyle.InkBleed,
        _ => TransitionStyle.Fade
    };

    // the battle map with the party on its spawn points and the troop's enemies on theirs. A battle that fails to load
    // fades back in on the story map instead of freezing the game
    private async Task EnterBattle()
    {
        if (gameStateService.Battle is not { } battle) return;

        try
        {
            var lineup = await battleSpawner.Lineup(battle.Request.Troop);
            await Load(battle.Request.BattleMap, new SpawnPoint { Direction = lineup.LeaderFacing }, lineup.LeaderAt, lineup.Bodies, Math.Max(1, battle.StorySpeed - 1));

            // the roster's bodies are on the map now, the leader's is the player
            lock (_lock)
            {
                foreach (var entry in lineup.Roster)
                {
                    var body = entry.Body is null ? gameStateService.Player : gameStateService.MapEntities.FirstOrDefault(x => x.Entity == entry.Body);
                    if (body is null) continue;

                    var team = entry.IsEnemy ? BattleFighter.EnemyTeam : BattleFighter.PartyTeam;
                    battle.Fighters.Add(new BattleFighter(body, entry.Stats, entry.IsEnemy, entry.Body is null, team));
                }
            }
        }
        catch
        {
            lock (_lock)
            {
                gameStateService.Battle = null;
                _phase = TransferPhase.FadingIn;
            }

            if (gameStateService.ActiveMap is { } map) _ = mapAudio.Play(map, FadeSeconds);
        }
    }

    private void UpdateCamera(GameMap map)
    {
        if (Camera.Target is null && Camera.Point is null) Camera.Follow(gameStateService.Player);
        if ((Camera.Point ?? Center(Camera.Target)) is not { } center) return;

        var scale = gameDataService.GridSize * gameDataService.ScaleFactor;
        var view = new Size(gameDataService.GameWidth, gameDataService.GameHeight);
        Camera.Update(center, view, new Size(map.Width * scale, map.Height * scale));
    }

    // the middle of the entity's main hitbox, or of the tile it stands on when it has none
    private Point? Center(MapEntity? entity)
    {
        if (entity?.GetModule<PositionModule>() is not { } position) return null;
        if (hitboxSystem.Main(entity) is { } hitbox) return new Point(hitbox.X + (hitbox.Width / 2.0), hitbox.Y + (hitbox.Height / 2.0));

        var tile = gameDataService.GridSize * gameDataService.ScaleFactor;
        return new Point(position.X + (tile / 2.0), position.Y + (tile / 2.0));
    }

    // a wading character is drawn twice: above the water as always, and the part under it before the water. Their
    // shadows go just before them
    private IEnumerable<SceneSprite> CharacterSprites()
    {
        return gameStateService.MapEntities
            .Where(x => x.HasModule<CharacterImageModule>())
            .Select(x => x.State<CharacterImageState>())
            .SelectMany(x => x.Wading ? new[] { x.Sprite, x.Underwater } : [x.Shadow, x.Sprite])
            .OfType<SceneSprite>();
    }

    private IEnumerable<SceneSprite> BalloonSprites()
    {
        return gameStateService.MapEntities
            .Select(x => x.State<BalloonState>().Sprite)
            .OfType<SceneSprite>();
    }

    #endregion

    #region Types

    private enum TransferPhase
    {
        None,
        FadingOut,
        Loading,
        FadingIn
    }

    #endregion
}
