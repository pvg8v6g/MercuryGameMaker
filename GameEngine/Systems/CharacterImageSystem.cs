using System.Collections.Concurrent;
using Windows.Foundation;
using GameEngine.Models;
using GameEngine.Scenes;
using GameEngine.Services.GameState;
using GameLibrary.Enumerations;
using GameLibrary.Models.Actions;
using GameLibrary.Models.Modules;
using GameLibrary.Models.Movements;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Graphics;
using GameLibrary.Utilities;
using MercuryLibrary.ImageComponents;

namespace GameEngine.Systems;

/// <summary>
/// Draws each entity's character sheet frame where the entity stands and animates the walk.
/// Sheets are measured while the map loads so an update never waits on an image.
/// </summary>
public class CharacterImageSystem(
    IGameDataService gameDataService,
    IGameStateService gameStateService,
    IGraphicsService graphicsService,
    HitboxSystem hitboxSystem,
    MapShadow mapShadow,
    MapCharacterShadows characterShadows,
    MapWater mapWater,
    MapGround mapGround) : IEntitySystem
{
    #region Properties

    // a paused map still shows its characters, they just stop walking
    public bool RunsWhilePaused => true;

    #endregion

    #region Constants

    private const int StandingFrame = 1;

    // how many updates each step frame is shown for
    private const int StepUpdates = 15;

    // how many updates of standing before the feet start over
    private const int IdleUpdates = 90;

    // wading: a character sinks this many pixels into the water for each level it's deep, down to about the chest
    private const float SubmergedPerDepth = 40;
    private const float MostSubmerged = 44;

    // how wide a character is where the water meets them, sheet pixels
    private const float BodyWidth = 22;

    #endregion

    #region Fields

    // full image path to the sheet's size in pixels
    private readonly ConcurrentDictionary<string, Size> _sheets = [];

    #endregion

    #region Load

    // every page is measured, not just the active one, so a page change never waits on an image
    public async Task Load(IReadOnlyList<MapEntity> entities)
    {
        // movement routes can change a character's image, those are measured too
        var routeImages = entities
            .SelectMany(x => x.Entity.Pages)
            .SelectMany(x => AllActions(x.Actions))
            .OfType<EntityMovementAction>()
            .SelectMany(x => x.Route)
            .OfType<CharacterImageMovement>()
            .Select(x => new CharacterImageModule { ImageName = x.CharacterName });
        var paths = entities
            .SelectMany(x => x.Entity.Pages)
            .SelectMany(x => x.Modules)
            .OfType<CharacterImageModule>()
            .Concat(routeImages)
            .Select(SheetPath)
            .OfType<string>()
            .Distinct()
            .Where(x => !_sheets.ContainsKey(x) && File.Exists(x));

        foreach (var path in paths)
        {
            var (width, height) = await graphicsService.GetImageDimensions(path);
            _sheets[path] = new Size(width, height);
        }
    }

    // a sheet a page brought in after the map loaded (a new leader, an actor's new image), drawn once it's measured
    public async Task Measure(string? imageName)
    {
        if (SheetPath(new CharacterImageModule { ImageName = imageName }) is not { } path || _sheets.ContainsKey(path) || !File.Exists(path)) return;

        var (width, height) = await graphicsService.GetImageDimensions(path);
        _sheets[path] = new Size(width, height);
    }

    #endregion

    #region Update

    public void Update(MapEntity entity)
    {
        if (entity.GetModule<CharacterImageModule>() is not { } image || entity.GetModule<PositionModule>() is not { } position) return;
        if (SheetPath(image) is not { } path || !_sheets.TryGetValue(path, out var sheet)) return;

        var state = entity.State<CharacterImageState>();
        var sprite = state.ImagePath == path && state.Index == image.Index && state.Sprite is not null
            ? state.Sprite
            : NewSprite(state, image, path);

        if (state.Walks)
        {
            FindCharacter(state, position);
            if (!gameStateService.IsTransferring && !gameStateService.IsFrozen && entity.GetModule<MovementModule>() is { } movementModule) Animate(state, movementModule, entity.State<MovementState>());
        }

        var viewport = Viewport(sheet, image.ImageName!, state, position.Direction);
        sprite.Picture.Viewport = viewport;

        // routes can fade a character or change how it blends
        var appearance = entity.State<AppearanceState>();
        sprite.Picture.Opacity = (float) appearance.Opacity;
        if (appearance.BlendMode is { } blendMode) sprite.Picture.BlendMode = blendMode;
        appearance.Tint.ApplyTo(sprite.Picture);
        // the level (position z) doesn't lift a character over the map, it sorts by its feet like everyone else
        sprite.Picture.Z = (int) position.SortZ;
        sprite.Tier = hitboxSystem.Tier(entity, position);
        sprite.X = position.X;
        sprite.Y = position.Y;
        sprite.Width = viewport.Width;
        sprite.Height = viewport.Height;
        sprite.SortY = position.Y + (viewport.Height * gameDataService.ScaleFactor);

        // standing in a cast shadow darkens the character, judged by where the feet are, not by what overlaps on screen
        // (the painted Shadow layer's, or the land's own sun shadows from its heights, whichever is deeper)
        var exposure = Math.Min(mapShadow.Exposure(position.X, sprite.SortY.Value, viewport.Width * gameDataService.ScaleFactor),
            characterShadows.SunExposure(state, sprite, viewport.Height));
        sprite.Picture.Brightness = exposure;
        Wade(entity, state, sprite, position, viewport);
        Stand(entity, state, sprite, position, viewport);

        // the shadows they throw, once they stand where they'll be drawn
        characterShadows.Shade(entity, state, sprite, image, exposure);
    }

    #endregion

    #region Private Methods

    // a page's actions and the actions inside its branches and switch cases
    private static IEnumerable<PageAction> AllActions(IEnumerable<PageAction> actions) => PageActions.All(actions);

    // on a map with heights the character stands on the ground at their feet, lifted by the height they stand at, and the
    // map art nearer the camera hides them (the part under the water too). They follow the ground up slopes and over bumps
    // and keep their height where their feet go behind a wall or a ledge
    private void Stand(MapEntity entity, CharacterImageState state, SceneSprite sprite, PositionModule position, Rect viewport)
    {
        if (mapGround.Heights is not { } heights || entity.IsErased)
        {
            state.Footing = null;
            sprite.Picture.GroundRow = null;
            state.Underwater?.Picture.GroundRow = null;
            return;
        }

        var scale = gameDataService.ScaleFactor;
        var rows = mapGround.RowsPerLevel;
        var x = (float) ((position.X / scale) + (viewport.Width / 2.0));
        var feetY = (float) ((sprite.SortY ?? position.Y) / scale) - 1;
        var level = HitboxSystem.Level(position);
        // a new map, a level change or a jump across the map (a Set Position, a cutscene) starts their height afresh
        var footing = state.Footing is { } last && state.GroundVersion == mapGround.Version && state.GroundLevel == level && !MapDepth.Jumped(last, x, feetY)
            ? MapDepth.Follow(heights, x, feetY, level, last, rows)
            : new MapDepth.Footing(MapDepth.Start(heights, x, feetY, level, rows), x, feetY);
        var height = footing.Height;
        state.Footing = footing;
        state.GroundVersion = mapGround.Version;
        state.GroundLevel = level;

        var row = MapDepth.GroundRow(feetY, height, rows);
        sprite.Picture.GroundRow = row;
        state.Underwater?.Picture.GroundRow = row;
    }

    // in the water the character is cut at the waterline: above it they're drawn as always, below it a copy is drawn
    // under the water so the water tints it, and the water rings them there with its ripples coming off them
    private void Wade(MapEntity entity, CharacterImageState state, SceneSprite sprite, PositionModule position, Rect viewport)
    {
        var scale = gameDataService.ScaleFactor;
        var x = (float) ((position.X / scale) + (viewport.Width / 2.0));
        var feetY = (float) ((sprite.SortY ?? position.Y) / scale) - 1;
        var depth = mapWater.HasWater && !entity.IsErased ? mapWater.WadingDepth(x, feetY, position.Z) : 0;
        if (depth <= 0)
        {
            if (state.Wading) mapWater.Leave(entity);
            state.Wading = false;
            sprite.Picture.Waterline = null;
            return;
        }

        // on a map with heights the depth is in levels, and the water buries them as deep as the art draws it (the same rows a
        // level lifts the rock walls); the water areas' own depth uses the old scale
        var perDepth = mapGround.Heights is null ? SubmergedPerDepth : (float) mapGround.RowsPerLevel;
        var line = (float) (viewport.Height - 1 - Math.Min(depth * perDepth, MostSubmerged));
        var under = state.Underwater ??= new SceneSprite(new PictureBox { WaterlineSide = WaterlineSide.Below });
        var picture = under.Picture;
        picture.ImagePath = sprite.Picture.ImagePath;
        picture.ScaleX = sprite.Picture.ScaleX;
        picture.ScaleY = sprite.Picture.ScaleY;
        picture.Viewport = viewport;
        picture.Opacity = sprite.Picture.Opacity;
        picture.BlendMode = sprite.Picture.BlendMode;
        picture.Brightness = sprite.Picture.Brightness;
        entity.State<AppearanceState>().Tint.ApplyTo(picture);
        picture.Z = mapWater.UnderwaterZ;
        under.X = sprite.X;
        under.Y = sprite.Y;
        under.Width = sprite.Width;
        under.Height = sprite.Height;
        under.SortY = sprite.SortY;
        foreach (var cut in (PictureBox[]) [sprite.Picture, picture])
        {
            cut.Waterline = line;
            cut.WaterlineWidth = BodyWidth;
            cut.WaterlineCurve = BodyWidth * Water.ContactSquash / 2;
        }

        state.Wading = true;
        mapWater.Wade(entity, x, feetY, (float) (position.Y / scale) + line, BodyWidth);
    }

    // a new sprite whenever the active page shows a different character
    private SceneSprite NewSprite(CharacterImageState state, CharacterImageModule image, string path)
    {
        var scale = (float) gameDataService.ScaleFactor;
        state.Sprite = new SceneSprite(new PictureBox { ImagePath = path, ScaleX = scale, ScaleY = scale, WaterlineSide = WaterlineSide.Above });
        state.ImagePath = path;
        state.Index = image.Index;

        // only sheets made of 3 by 4 characters can walk, anything else shows the picked cell as it is
        var (columns, rows) = graphicsService.GetCharacterDivisions(image.ImageName!);
        state.Walks = (int) columns % 3 == 0 && (int) rows % 4 == 0;
        state.Column = state.Walks ? image.Index / 3 * 3 : image.Index;
        state.Row = 0;
        state.Frame = 1;
        state.SteppingIndex = 1;
        return state.Sprite;
    }

    // the editor saves the picked row as the direction (4 to 7 on the lower half of a sheet), that row tells the
    // character apart and the direction is what is left over, so turning keeps the same character
    private static void FindCharacter(CharacterImageState state, PositionModule position)
    {
        if ((int) position.Direction < 4) return;

        state.Row = (int) position.Direction / 4 * 4;
        position.Direction = (Direction) ((int) position.Direction % 4);
    }

    // standing shows the middle frame, walking (or stepping in place) cycles step, stand, other step, stand
    private static void Animate(CharacterImageState state, MovementModule movementModule, MovementState movement)
    {
        // steps in place animates the feet standing still too, no stepping slides when it walks
        if (movementModule.AutoStepping || (movementModule.Stepping && movement.Stepped))
        {
            state.NotMovingTimer = 0;

            // the first step shows straight away so even a tap of the key takes a step
            if (!state.Walking)
            {
                state.Walking = true;
                TakeStep(state);
                return;
            }

            if (++state.SteppingTimer < StepUpdates) return;

            // a step passes through standing before the other foot
            if (state.Frame == StandingFrame) TakeStep(state);
            else
            {
                state.Frame = StandingFrame;
                state.SteppingTimer = 0;
            }

            return;
        }

        state.Walking = false;

        // a step that was just taken finishes showing before the character stands
        if (state.Frame != StandingFrame && ++state.SteppingTimer < StepUpdates) return;

        state.Frame = StandingFrame;
        state.SteppingTimer = 0;

        // after standing a while the next walk starts on the first foot again
        if (++state.NotMovingTimer <= IdleUpdates) return;
        state.SteppingIndex = StandingFrame;
        state.NotMovingTimer = 0;
    }

    // swaps to the other foot, so tapping the key walks left foot, right foot instead of the same foot every time
    private static void TakeStep(CharacterImageState state)
    {
        state.SteppingIndex = state.SteppingIndex == 0 ? 2 : 0;
        state.Frame = state.SteppingIndex;
        state.SteppingTimer = 0;
    }

    private string? SheetPath(CharacterImageModule image)
    {
        return string.IsNullOrEmpty(image.ImageName) ? null : Path.Combine(graphicsService.GetCharacterPath(), image.ImageName);
    }

    // the cell of the sheet showing the character facing the direction, each direction is a row of frames
    private Rect Viewport(Size sheet, string fileName, CharacterImageState state, Direction direction)
    {
        var (columns, rows) = graphicsService.GetCharacterDivisions(fileName);
        var w = sheet.Width / columns;
        var h = sheet.Height / rows;
        var facing = direction == Direction.None ? (int) Direction.Down : (int) direction;
        var column = state.Walks ? state.Column + state.Frame : state.Column;
        var row = state.Row + facing;
        return new Rect(column * w, row * h, w, h);
    }

    #endregion
}
