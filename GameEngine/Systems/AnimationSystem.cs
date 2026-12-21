using System.Collections.Concurrent;
using GameEngine.Models;
using GameEngine.Scenes;
using GameLibrary.Models.Actions;
using GameLibrary.Models.Animations;
using GameLibrary.Models.Artes;
using GameLibrary.Models.Modules;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Graphics;
using GameLibrary.Services.Media;
using GameLibrary.Utilities;
using Microsoft.UI;
using MercuryLibrary.ImageComponents;
using Windows.Foundation;
using GameLibrary.Utilities.Collections;

namespace GameEngine.Systems;

/// <summary>
/// Plays animations (made on the Animations page) on entities. An animation is a list of cells per frame: each cell
/// is one square of an animation sheet (5 across) placed around the entity's middle, feet or head (its anchor), with
/// its own scale, turn, colour, opacity and blend, and a sound on the frame it starts. Sounds can also stand on their own, with no cell, so
/// an animation can be only sounds. One frame is one update, the way the Animations page
/// plays them. Many animations can play on one entity at once, each goes away after its last frame.
/// Runs after the character images so the animation sits on the character where it was drawn this update.
/// An animation can play behind: on its target's level under every character and prop, over the ground.
/// </summary>
public class AnimationSystem(IGameDataService gameDataService, IGraphicsService graphicsService, IAudioService audioService, MapGround mapGround) : IEntitySystem
{
    #region Constants

    // animations draw over the map and everyone on it, under the balloons
    private const int AnimationZ = 9_000;

    // shockwaves and heat bend the map and everyone on it, the animation's own cells stay sharp over them
    private const int DistortionZ = AnimationZ - 1;

    // an animation that plays behind sits on its target's level, sorted ahead of every character and prop standing
    // there (they sort by where they meet the ground), so it covers only the ground. Its shockwaves and heat go first,
    // so they bend the ground and its own cells stay sharp over them
    private const double BehindCellSortY = -1_000_000_000;
    private const double BehindDistortionSortY = -2_000_000_000;

    // Effekseer ground parts (a magic circle) sort between the two: over the ground's bending, under the cells
    private const double BehindGroundSortY = -1_500_000_000;

    // an animation sheet is this many cells across, the cells are square
    private const int SheetColumns = 5;

    #endregion

    #region Fields

    // full sheet path to the size of one of its cells, in unscaled pixels
    private readonly ConcurrentDictionary<string, double> _cellSizes = [];

    // animations playing in the middle of the screen rather than on an entity (a battle's Victory or Defeat banner)
    private readonly List<PlayingAnimation> _screen = [];

    #endregion

    #region Load

    // the animations the map's pages can play are measured with the map, so they start straight away. A banner from the
    // map being left doesn't follow the party onto the next one
    public async Task Load(IReadOnlyList<MapEntity> entities)
    {
        _screen.Clear();

        foreach (var id in MapAnimations(entities)) await Measure(Find(id));
    }

    #endregion

    #region Methods

    // the sheets of the animations the map's pages can play, for the map to preload with its other images
    public IEnumerable<string> SheetPaths(IEnumerable<MapEntity> entities)
    {
        return MapAnimations(entities)
            .Select(Find)
            .OfType<Animation>()
            .SelectMany(Sheets)
            .Distinct();
    }

    // the animations the map's pages play: their Show Animation actions and the pages' looping animations
    private static IEnumerable<Guid?> MapAnimations(IEnumerable<MapEntity> entities)
    {
        var pages = entities.SelectMany(x => x.Entity.Pages).ToArray();
        return pages
            .SelectMany(x => AllActions(x.Actions))
            .OfType<EntityAnimationAction>()
            .Select(x => x.AnimationId)
            .Concat(pages.Select(x => x.LoopingAnimationId))
            .Where(x => x is not null)
            .Distinct();
    }

    // starts the animation on the entity from its first frame. An animation whose sheets aren't measured yet (one no
    // page on the map plays) starts once they are, a frame or two later
    // an animation can be mirrored, turned and moved about the middle of the entity, for an arte that moves and rotates
    // one animation for each way its user faces
    // gives back the playing animation, to check on or stop (null when there's nothing to play)
    public PlayingAnimation? Play(MapEntity entity, Guid? animationId, ArteAnimationPlacement? placement = null)
    {
        // the last frame with a cell, a tint, a sound, or a shockwave or heat still going
        if (Find(animationId) is not { } animation || animation.LastFrame() is var lastFrame && lastFrame < 1) return null;

        var playing = new PlayingAnimation(animation, lastFrame) { Placement = placement };
        entity.State<AnimationState>().Playing.Add(playing);
        if (Sheets(animation).All(_cellSizes.ContainsKey)) return playing;

        playing.Waiting = true;
        _ = MeasureThen(animation, playing);
        return playing;
    }

    public bool IsPlaying(MapEntity entity) => entity.State<AnimationState>().Playing.Count > 0;

    public bool IsPlaying(MapEntity entity, PlayingAnimation playing) => entity.State<AnimationState>().Playing.Contains(playing);

    // ends it before its last frame (a cast that's over), its tint fading out as it would at the end
    public void Stop(MapEntity entity, PlayingAnimation playing)
    {
        var state = entity.State<AnimationState>();
        if (!state.Playing.Contains(playing)) return;

        FadeOutTint(entity, playing);
        state.Playing.Remove(playing);
    }

    // starts the animation in the middle of the screen, where it stays while the camera moves. It has no target, so its
    // tints and its Plays Behind setting do nothing
    public void PlayOnScreen(Guid? animationId)
    {
        if (Find(animationId) is not { } animation || animation.LastFrame() is var lastFrame && lastFrame < 1) return;

        var playing = new PlayingAnimation(animation, lastFrame);
        _screen.Add(playing);
        if (Sheets(animation).All(_cellSizes.ContainsKey)) return;

        playing.Waiting = true;
        _ = MeasureThen(animation, playing);
    }

    public bool IsPlayingOnScreen => _screen.Count > 0;

    // the cells showing this update, for the scene to draw
    public IEnumerable<SceneSprite> Sprites(IEnumerable<MapEntity> entities)
    {
        return entities.SelectMany(x => x.State<AnimationState>().Playing).Concat(_screen).SelectMany(x => x.Showing);
    }

    #endregion

    #region Update

    public void Update(MapEntity entity)
    {
        var state = entity.State<AnimationState>();
        UpdateLoop(entity, state);
        if (state.Playing.Count == 0) return;
        if (entity.IsErased)
        {
            state.Playing.Clear();
            return;
        }

        var behind = Behind(entity);
        foreach (var playing in state.Playing.ToArray())
        {
            if (playing.Waiting) continue;

            var (centerX, centerY) = Center(entity, playing.Animation);

            if (++playing.Frame > playing.LastFrame)
            {
                FadeOutTint(entity, playing);
                state.Playing.Remove(playing);
                continue;
            }

            TintTarget(entity, playing);
            PlaySounds(playing);
            ShowFrame(playing, centerX, centerY);
            ShowDistortions(playing, centerX, centerY);
            ShowEffekseers(playing, centerX, centerY);
            ShowLights(playing, centerX, centerY, Feet(entity));
            if (playing.Animation.PlaysBehind) PutBehind(playing, behind);
            PutGroundBehind(playing, behind);
        }
    }

    // the active page's looping animation: started when the page has one, again each time it ends, and stopped when the
    // page changes to one with another (or none) or the entity is erased
    private void UpdateLoop(MapEntity entity, AnimationState state)
    {
        var wanted = entity.IsErased ? null : entity.ActivePage?.LoopingAnimationId;
        if (state.Loop is { } loop)
        {
            var playing = state.Playing.Contains(loop);
            if (playing && loop.Animation.Guid == wanted) return;

            if (playing) Stop(entity, loop);
            state.Loop = null;
        }

        if (wanted is not null) state.Loop = Play(entity, wanted);
    }

    // the screen animations move on a frame, around the middle of what the camera shows (called by the scene once the
    // camera has moved for this update, so they don't trail it)
    public void UpdateScreen(GameCamera camera)
    {
        if (_screen.Count == 0) return;

        var centerX = camera.X + (gameDataService.GameWidth / 2.0);
        var centerY = camera.Y + (gameDataService.GameHeight / 2.0);
        foreach (var playing in _screen.ToArray())
        {
            if (playing.Waiting) continue;

            if (++playing.Frame > playing.LastFrame)
            {
                _screen.Remove(playing);
                continue;
            }

            PlaySounds(playing);
            ShowFrame(playing, centerX, centerY);
            ShowDistortions(playing, centerX, centerY);
            ShowEffekseers(playing, centerX, centerY);
            ShowLights(playing, centerX, centerY, null);
        }
    }

    #endregion

    #region Private Methods

    private void ShowFrame(PlayingAnimation playing, double centerX, double centerY)
    {
        var scale = gameDataService.ScaleFactor;
        playing.Showing.Clear();
        foreach (var effect in playing.Animation.Effects.Where(x => x.Frame == playing.Frame).OrderBy(x => x.Cell))
        {
            if (string.IsNullOrEmpty(effect.Name)) continue;

            var path = Path.Combine(graphicsService.GetAnimationImagesPath(), effect.Name);
            if (!_cellSizes.TryGetValue(path, out var size)) continue;

            // the canvas scales a picture around its middle: the middle of the cell goes on the effect's spot
            var sprite = playing.Cell(effect.Cell, path, AnimationZ);
            var picture = sprite.Picture;
            picture.Viewport = new Rect(effect.Index % SheetColumns * size, effect.Index / SheetColumns * size, size, size);
            var (scaleX, scaleY, rotate) = playing.Placement?.Turn(effect.ScaleX, effect.ScaleY, effect.Rotate) ?? (effect.ScaleX, effect.ScaleY, effect.Rotate);
            picture.ScaleX = (float) (scaleX * scale);
            picture.ScaleY = (float) (scaleY * scale);
            picture.Rotate = (float) rotate;
            picture.Opacity = (float) effect.Opacity;
            picture.Hue = (float) effect.Hue;
            picture.Contrast = (float) effect.Contrast;
            picture.Saturation = (float) effect.Saturation;
            picture.Brightness = (float) effect.Brightness;
            picture.BlendMode = effect.BlendMode;
            sprite.Width = size;
            sprite.Height = size;
            var (x, y) = Placed(playing, effect.X, effect.Y);
            sprite.X = centerX + (x * scale) - (size * scale / 2.0);
            sprite.Y = centerY + (y * scale) - (size * scale / 2.0);
            playing.Showing.Add(sprite);
        }
    }

    // the animation's sounds on this frame
    private void PlaySounds(PlayingAnimation playing)
    {
        foreach (var sound in playing.Animation.Sounds.Where(x => x.Frame == playing.Frame))
        {
            if (!string.IsNullOrEmpty(sound.Name)) audioService.PlaySfx(sound.Name, sound.Volume, sound.Pitch);
        }
    }

    // the shockwaves, heat, lightning and smoke going on this frame, around the middle of the target
    private void ShowDistortions(PlayingAnimation playing, double centerX, double centerY)
    {
        var scale = gameDataService.ScaleFactor;
        var frame = playing.Frame;
        foreach (var shockwave in playing.Animation.Shockwaves.Where(x => frame >= x.Frame && frame <= x.LastFrame))
        {
            var sprite = playing.Distortion(shockwave, () => new Shockwave { Z = DistortionZ });
            shockwave.ApplyTo((Shockwave) sprite.Picture, frame - shockwave.Frame, scale);

            // a shockwave is placed by its middle, it has no picture for the renderer to size
            var (x, y) = Placed(playing, shockwave.X, shockwave.Y);
            sprite.X = centerX + (x * scale);
            sprite.Y = centerY + (y * scale);
            playing.Showing.Add(sprite);
        }

        foreach (var heat in playing.Animation.HeatHazes.Where(x => frame >= x.Frame && frame <= x.LastFrame))
        {
            var sprite = playing.Distortion(heat, () => new HeatHaze { Z = DistortionZ });
            heat.ApplyTo((HeatHaze) sprite.Picture, frame - heat.Frame, scale);

            // heat is placed by its top left. Its middle moves with the animation, the box itself doesn't turn
            var (x, y) = Placed(playing, heat.X, heat.Y);
            sprite.X = centerX + ((x - (heat.Width / 2.0)) * scale);
            sprite.Y = centerY + ((y - (heat.Height / 2.0)) * scale);
            playing.Showing.Add(sprite);
        }

        // lightning is placed by its start, its end is how far from there; both turn with the animation
        foreach (var lightning in playing.Animation.Lightnings.Where(x => frame >= x.Frame && frame <= x.LastFrame))
        {
            var sprite = playing.Distortion(lightning, () => new Lightning { Z = DistortionZ });
            var bolt = (Lightning) sprite.Picture;
            lightning.ApplyTo(bolt, frame - lightning.Frame, scale, playing.Seed);

            var (startX, startY) = Placed(playing, lightning.StartX, lightning.StartY);
            var (endX, endY) = Placed(playing, lightning.EndX, lightning.EndY);
            sprite.X = centerX + (startX * scale);
            sprite.Y = centerY + (startY * scale);
            bolt.ToX = (float) ((endX - startX) * scale);
            bolt.ToY = (float) ((endY - startY) * scale);
            playing.Showing.Add(sprite);
        }

        // smoke is placed by the spot it comes out of; every cloud in a play gets its own seed
        var cloud = 0;
        foreach (var smoke in playing.Animation.Smokes.Where(x => frame >= x.Frame && frame <= x.LastFrame))
        {
            var sprite = playing.Distortion(smoke, () => new Smoke { Z = DistortionZ });
            smoke.ApplyTo((Smoke) sprite.Picture, frame - smoke.Frame, scale, playing.Seed + (++cloud * 7919));

            var (x, y) = Placed(playing, smoke.X, smoke.Y);
            sprite.X = centerX + (x * scale);
            sprite.Y = centerY + (y * scale);
            playing.Showing.Add(sprite);
        }
    }

    // the lights the animation gives off on this frame, around the middle of the target, faded in and out at their ends.
    // On a map with heights each stands over the target's feet, held up to its spot; without heights (or on the screen)
    // it's a flat circle on its spot. A light is drawn over the whole map, so its sprite sits at the map's top left
    private void ShowLights(PlayingAnimation playing, double centerX, double centerY, double? feetY)
    {
        var scale = gameDataService.ScaleFactor;
        var frame = playing.Frame;
        var heights = feetY is null ? null : mapGround.Heights;
        var rows = mapGround.RowsPerLevel;
        foreach (var layer in playing.Animation.Lights.Where(x => frame >= x.Frame && frame <= x.LastFrame))
        {
            var sprite = playing.Distortion(layer, () => LightBuilder.Create(layer.Light, null, rows, scale));
            var point = (PointLight) sprite.Picture;
            var (x, y) = Placed(playing, layer.X, layer.Y);
            var spotX = (centerX / scale) + x;
            var spotY = (centerY / scale) + y;
            point.Heights = heights;
            point.GroundX = (float) spotX;
            if (heights is not null && feetY is { } feet && rows > 0)
            {
                point.GroundY = (float) ((feet / scale) - 1);
                point.Elevation = (float) Math.Max(0.0, ((feet / scale) - spotY) / rows);
            }
            else
            {
                point.GroundY = (float) spotY;
                point.Elevation = 0;
            }

            point.Intensity = (float) layer.Light.Intensity * layer.FadeAt(frame);
            sprite.X = 0;
            sprite.Y = 0;
            playing.Showing.Add(sprite);
        }
    }

    // the bottom of the character as it's drawn, or of the tile it stands on (scaled map pixels)
    private double? Feet(MapEntity entity)
    {
        var scale = gameDataService.ScaleFactor;
        if (entity.State<CharacterImageState>().Sprite is { } sprite) return sprite.Y + (sprite.Height * scale);
        return entity.GetModule<PositionModule>() is { } position ? position.Y + (gameDataService.GridSize * scale) : null;
    }

    // the Effekseer effects playing on this frame, around the middle of the target. Each one starts when it first shows
    // and stops when it's no longer handed to the canvas (its last frame, or the animation ending). It turns and mirrors
    // with the animation's placement, the same as the cells
    private void ShowEffekseers(PlayingAnimation playing, double centerX, double centerY)
    {
        var scale = gameDataService.ScaleFactor;
        var frame = playing.Frame;
        var (turn, mirror) = playing.Placement?.EffectTurn() ?? (0, false);
        foreach (var layer in playing.Animation.Effekseers.Where(x => frame >= x.Frame && frame <= x.LastFrame))
        {
            if (string.IsNullOrEmpty(layer.File)) continue;

            var path = Path.Combine(graphicsService.GetEffekseerPath(), layer.File);
            var sprite = playing.Effekseer(layer, path, AnimationZ);
            layer.ApplyTo((EffekseerEffect) sprite.Picture, path, scale, turn, mirror, playing.Animation.Tilt);

            var (x, y) = Placed(playing, layer.X, layer.Y);
            sprite.X = centerX + (x * scale);
            sprite.Y = centerY + (y * scale);
            playing.Showing.Add(sprite);
            if (layer.GroundParts.Count == 0) continue;

            // its ground parts, drawn again from the same playing effect under the characters (see PutGroundBehind)
            var ground = playing.EffekseerGround(layer);
            layer.ApplyGroundTo((EffekseerEffect) ground.Picture, (EffekseerEffect) sprite.Picture);
            ground.X = sprite.X;
            ground.Y = sprite.Y;
            playing.Showing.Add(ground);
        }
    }

    // the Effekseer ground parts go on the target's own level, under everyone standing on it and over the ground's own
    // shockwaves and heat, whether or not the rest of the animation plays behind
    private static void PutGroundBehind(PlayingAnimation playing, (int Z, int Tier) behind)
    {
        foreach (var sprite in playing.Showing.Where(x => x.Picture is EffekseerEffect { Source: not null }))
        {
            sprite.Picture.Z = behind.Z;
            sprite.Tier = behind.Tier;
            sprite.SortY = BehindGroundSortY;
        }
    }

    // moves what's showing to the target's own level, ahead of everyone standing on it (see BehindCellSortY)
    private static void PutBehind(PlayingAnimation playing, (int Z, int Tier) behind)
    {
        foreach (var sprite in playing.Showing)
        {
            sprite.Picture.Z = behind.Z;
            sprite.Tier = behind.Tier;
            sprite.SortY = sprite.Picture is Shockwave or HeatHaze or Lightning or Smoke ? BehindDistortionSortY : BehindCellSortY;
        }
    }

    // the level the target is drawn on: its character's layer and tier, or its position's for one with no picture
    private static (int Z, int Tier) Behind(MapEntity entity)
    {
        if (entity.State<CharacterImageState>().Sprite is { } sprite) return (sprite.Picture.Z, sprite.Tier);

        return ((int) (entity.GetModule<PositionModule>()?.SortZ ?? 0), SceneSprite.TopTier);
    }

    // a spot in the animation (unscaled pixels from the target's middle), mirrored, turned and moved by its placement
    private static (double X, double Y) Placed(PlayingAnimation playing, double x, double y)
    {
        return playing.Placement?.Place(x, y) ?? (x, y);
    }

    // the animation's tints on this frame, on the entity it plays on
    private static void TintTarget(MapEntity entity, PlayingAnimation playing)
    {
        foreach (var tint in playing.Animation.TargetTints.Where(x => x.Frame == playing.Frame))
        {
            entity.State<AppearanceState>().Tint.To(tint.Color.ToColorOr(Colors.White), tint.Strength, tint.BlendMode, tint.FadeFrames);
            playing.LastTint = tint;
        }
    }

    // a tint the animation left on fades out when it ends, over the frames it faded in with
    private static void FadeOutTint(MapEntity entity, PlayingAnimation playing)
    {
        if (playing.LastTint is not { Strength: > 0 } tint) return;

        entity.State<AppearanceState>().Tint.Out(tint.FadeFrames);
    }

    // where the animation's 0,0 sits on the character as it's drawn, or on the tile it stands on when it has no picture
    // (scaled map pixels): the middle across, and its anchor's height (the picture's middle, feet or head)
    private (double X, double Y) Center(MapEntity entity, Animation animation)
    {
        var scale = gameDataService.ScaleFactor;
        if (entity.State<CharacterImageState>().Sprite is { } sprite) return (sprite.X + (sprite.Width * scale / 2.0), animation.AnchorY(sprite.Y, sprite.Height * scale));

        var tile = gameDataService.GridSize * scale;
        return entity.GetModule<PositionModule>() is { } position ? (position.X + (tile / 2.0), animation.AnchorY(position.Y, tile)) : (0, 0);
    }

    private Animation? Find(Guid? id) => id is { } guid ? gameDataService.Animations.ById(guid) : null;

    private IEnumerable<string> Sheets(Animation animation)
    {
        return animation.Effects
            .Select(x => x.Name)
            .OfType<string>()
            .Where(x => x.Length > 0)
            .Distinct()
            .Select(x => Path.Combine(graphicsService.GetAnimationImagesPath(), x));
    }

    private async Task Measure(Animation? animation)
    {
        if (animation is null) return;

        foreach (var path in Sheets(animation).Where(x => !_cellSizes.ContainsKey(x) && File.Exists(x)))
        {
            var (width, _) = await graphicsService.GetImageDimensions(path);
            _cellSizes[path] = width / SheetColumns;
        }
    }

    private async Task MeasureThen(Animation animation, PlayingAnimation playing)
    {
        try
        {
            await Measure(animation);
        }
        finally
        {
            playing.Waiting = false;
        }
    }

    // a page's actions and the actions inside its branches and switch cases
    private static IEnumerable<PageAction> AllActions(IEnumerable<PageAction> actions) => PageActions.All(actions);

    #endregion
}
