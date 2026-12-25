using System.Collections.ObjectModel;
using Windows.Foundation;
using GameLibrary.Models.GameMaps;
using GameMaker.UX.Models.MainPage;
using MercuryLibrary.Enumerations;
using MercuryLibrary.ImageComponents;

namespace GameMaker.UX.Utilities;

/// <summary>
/// Owns the sprites a GameCanvasView draws for a map. Sprites are stored in world space and translated by the camera.
/// The canvas draws in collection order (it ignores Z), so every sprite is inserted in z order: lowest z first and,
/// on the same z, the sprite whose bottom edge is higher up the map first.
/// </summary>
public sealed class MapScene
{
    #region Fields

    private readonly Dictionary<PictureBox, SceneSprite> _sprites = [];

    #endregion

    #region Properties

    // swapped for a new list on every Clear, never emptied: the canvas draws on its own thread, and emptying and refilling
    // the list it's drawing shows the map half built or not at all for a frame (the map flashes)
    public ObservableCollection<PictureBox> Sprites { get; private set; } = [];

    #endregion

    #region Methods

    // starts a new list to build the scene in, the canvas keeps drawing the old one until it's handed the new one. Never
    // Remove either: the canvas disposes the cached bitmap on Remove even when another sprite still shares it
    public void Clear()
    {
        _sprites.Clear();
        Sprites = [];
    }

    // full map images are optional, a map without one simply doesn't draw that layer
    public PictureBox? AddImage(MapImageSettings settings, string imagePath, double worldX = 0, double worldY = 0)
    {
        if (!File.Exists(imagePath)) return null;
        return Add(imagePath, worldX, worldY, settings.Z, null, (float) settings.Opacity, settings.MapBlendMode);
    }

    // sortBottom: the line it sorts by on its z, the bottom of the picture unless given (props sort by their base plus offset)
    public PictureBox Add(string imagePath, double worldX, double worldY, double z, Rect? viewport = null, float opacity = 1.0f, BlendMode? blendMode = null,
        double? sortBottom = null)
    {
        var sprite = new PictureBox
        {
            ImagePath = imagePath,
            Viewport = viewport,
            Opacity = opacity,
            BlendMode = blendMode
        };

        Insert(sprite, new SceneSprite(new Point(worldX, worldY), z, sortBottom ?? worldY + (viewport?.Height ?? 0), opacity));
        return sprite;
    }

    // something that draws itself (the water) rather than an image, placed at the map's top left (or a point) on its own z
    public void AddDrawn(PictureBox sprite, double z, double worldX = 0, double worldY = 0) =>
        Insert(sprite, new SceneSprite(new Point(worldX, worldY), z, 0, 1.0f));

    // something another picture places on screen (a waterfall puts its mist at its foot), the camera leaves it alone
    public void AddPlacedBy(PictureBox sprite, double z) => Insert(sprite, new SceneSprite(new Point(0, 0), z, 0, 1.0f, PlacesItself: true));

    // takes out a picture nothing else on the map uses. The canvas lets go of its bitmap
    public void Remove(string imagePath)
    {
        foreach (var sprite in Sprites.Where(x => x.ImagePath == imagePath).ToArray())
        {
            Sprites.Remove(sprite);
            _sprites.Remove(sprite);
        }
    }

    // moving does not re-sort, rebuild the scene once the move is finished
    public void Move(PictureBox sprite, double worldX, double worldY, EditorCamera camera)
    {
        if (!_sprites.TryGetValue(sprite, out var scene)) return;
        _sprites[sprite] = scene with { World = new Point(worldX, worldY) };
        Apply(sprite, camera);
    }

    // every sprite in draw order with where it is on the map and the opacity it was added at (the editor fades the
    // characters and props of other tools on screen, an exported image shows them as the game does)
    public IEnumerable<(PictureBox Picture, Point World, float Opacity)> Placed() => Sprites.Select(x => (x, _sprites[x].World, _sprites[x].Opacity));

    public void ApplyCamera(EditorCamera camera)
    {
        foreach (var sprite in Sprites) Apply(sprite, camera);
    }

    #endregion

    #region Private Methods

    // after everything that sorts before or level with it, so equal sprites keep the order they were added in
    private void Insert(PictureBox sprite, SceneSprite scene)
    {
        _sprites[sprite] = scene;
        var index = Sprites.Count;
        while (index > 0 && Compare(scene, _sprites[Sprites[index - 1]]) < 0) index--;
        Sprites.Insert(index, sprite);
    }

    private void Apply(PictureBox sprite, EditorCamera camera)
    {
        if (!_sprites.TryGetValue(sprite, out var scene) || scene.PlacesItself) return;
        sprite.X = (int) Math.Round(scene.World.X - camera.X);
        sprite.Y = (int) Math.Round(scene.World.Y - camera.Y);
    }

    private static int Compare(SceneSprite a, SceneSprite b)
    {
        var z = a.Z.CompareTo(b.Z);
        return z != 0 ? z : a.Bottom.CompareTo(b.Bottom);
    }

    #endregion

    #region Types

    private sealed record SceneSprite(Point World, double Z, double Bottom, float Opacity, bool PlacesItself = false);

    #endregion
}
