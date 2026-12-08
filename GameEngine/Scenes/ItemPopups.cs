using Windows.Foundation;
using GameEngine.Models;
using GameEngine.Pages;
using GameEngine.Systems;
using GameLibrary.Models.Actions;
using GameLibrary.Models.Items;
using GameLibrary.Models.Modules;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Graphics;
using MercuryLibrary.ImageComponents;

namespace GameEngine.Scenes;

/// <summary>
/// An item the party just got, popping up out of the entity that gave it (a chest): its icon from the icon sheet's
/// No Background twin (the framed icon only when there's no twin, as on the battle map) springs up a tile, hangs there
/// bobbing a moment and fades away. Several given at the same moment spring up side by side in a row centred on it.
/// </summary>
public class ItemPopups(IGameDataService gameDataService, IGraphicsService graphicsService, HitboxSystem hitboxSystem)
{
    #region Constants

    // every icon sheet is this many icons across (Graphics\Icons\README.md)
    private const int SheetColumns = 16;

    // over the map, its layers and everyone on it, like a balloon
    private const int PopupZ = 10_000;

    // how long each part takes, in milliseconds: springing up, hanging there, fading away
    private const int RiseTime = 350;
    private const int HoldTime = 900;
    private const int FadeTime = 300;

    // how far it springs up, in tiles, and where it starts: a little above the middle of the entity's feet
    private const double RiseTiles = 1.0;
    private const double StartTiles = 0.25;

    // how far apart, in tiles, items popping up together stand
    private const double SpacingTiles = 2.0 / 3.0;

    // how far it bobs while it hangs, in unscaled pixels, and how fast
    private const double BobHeight = 1.5;
    private const double BobSpeed = 0.15;

    #endregion

    #region Fields

    private readonly List<Popup> _popups = [];

    #endregion

    #region Properties

    // the pictures to draw this update
    public IEnumerable<SceneSprite> Sprites => _popups.Select(x => x.Sprite).ToArray();

    #endregion

    #region Methods

    // the sheets the map's popups are drawn from, so the map can preload them with its other images
    public IEnumerable<string> SheetPaths(IEnumerable<MapEntity> entities)
    {
        var items = AllItems().ToArray();
        return entities
            .SelectMany(x => x.Entity.Pages)
            .SelectMany(x => PageActions.All(x.Actions))
            .OfType<ChangeItemAction>()
            .Where(x => x is { ShowPopup: true, Amount: > 0 })
            .Select(x => items.FirstOrDefault(item => item.Guid == x.ItemId)?.Icon)
            .Where(x => x is { IsNone: false })
            .Select(x => graphicsService.GetDropSheetPath(x!.Sheet))
            .Distinct()
            .Where(File.Exists);
    }

    /// <summary>
    /// Pops the item's icon up out of the entity. An item without an icon (or whose sheet is missing) shows nothing.
    /// </summary>
    public Popup? Show(MapEntity entity, Guid itemId)
    {
        if (AllItems().FirstOrDefault(x => x.Guid == itemId) is not { Icon: { IsNone: false } icon }) return null;

        var path = graphicsService.GetDropSheetPath(icon.Sheet);
        if (!File.Exists(path)) return null;

        var size = graphicsService.IconSize;
        var scale = gameDataService.ScaleFactor;
        var picture = new PictureBox
        {
            ImagePath = path,
            Z = PopupZ,
            Opacity = 0,
            ScaleX = (float) scale,
            ScaleY = (float) scale,
            Viewport = new Rect((icon.Index % SheetColumns) * size, (icon.Index / SheetColumns) * size, size, size)
        };

        var popup = new Popup(entity, new SceneSprite(picture) { Width = size, Height = size }, Start(entity));
        _popups.Add(popup);
        Spread(entity);
        return popup;
    }

    public bool IsPlaying(Popup popup) => _popups.Contains(popup);

    // called once an update while the map isn't paused
    public void Update()
    {
        foreach (var popup in _popups.ToArray())
        {
            popup.Age++;
            if (popup.Age >= Updates(RiseTime) + Updates(HoldTime) + Updates(FadeTime)) _popups.Remove(popup);
            else Place(popup);
        }
    }

    // the map changed: they belong to the one being left
    public void Clear() => _popups.Clear();

    #endregion

    #region Private Methods

    // those from this entity that started this update stand in a row centred over it
    private void Spread(MapEntity entity)
    {
        var together = _popups.Where(x => x.Entity == entity && x.Age == 0).ToArray();
        var spacing = SpacingTiles * gameDataService.GridSize * gameDataService.ScaleFactor;
        for (var i = 0; i < together.Length; i++)
        {
            together[i].OffsetX = (i - ((together.Length - 1) / 2.0)) * spacing;
            Place(together[i]);
        }
    }

    private IEnumerable<Item> AllItems()
    {
        return gameDataService.Consumables.Cast<Item>()
            .Concat(gameDataService.Ingredients)
            .Concat(gameDataService.Materials)
            .Concat(gameDataService.Equipment);
    }

    private int Updates(int milliseconds) => Math.Max(1, gameDataService.Updates(milliseconds));

    // the middle of the entity's feet, a little up; its tile's middle when it has no feet
    private Point Start(MapEntity entity)
    {
        var tile = gameDataService.GridSize * gameDataService.ScaleFactor;
        if (hitboxSystem.Main(entity) is { } feet) return new Point(feet.X + (feet.Width / 2.0), feet.Y + (feet.Height / 2.0) - (tile * StartTiles));
        if (entity.GetModule<PositionModule>() is { } position) return new Point(position.X + (tile / 2.0), position.Y + (tile / 2.0) - (tile * StartTiles));
        return new Point();
    }

    // springs up past the top and settles back (an ease out with a little overshoot), fading in as it goes, then
    // hangs bobbing and fades out
    private void Place(Popup popup)
    {
        var scale = gameDataService.ScaleFactor;
        var tile = gameDataService.GridSize * scale;
        var rise = Updates(RiseTime);
        var hold = Updates(HoldTime);
        var fade = Updates(FadeTime);

        double lift;
        double opacity;
        if (popup.Age < rise)
        {
            var t = (double) popup.Age / rise;
            lift = EaseOutBack(t);
            opacity = Math.Min(1.0, t * 3);
        }
        else
        {
            lift = 1.0;
            var past = popup.Age - rise - hold;
            opacity = past <= 0 ? 1.0 : 1.0 - ((double) past / fade);
        }

        var bob = popup.Age < rise ? 0 : Math.Sin((popup.Age - rise) * BobSpeed) * BobHeight * scale;
        var sprite = popup.Sprite;
        var size = sprite.Width * scale;
        sprite.X = popup.Start.X + popup.OffsetX - (size / 2.0);
        sprite.Y = popup.Start.Y - (size / 2.0) - (lift * RiseTiles * tile) - bob;
        sprite.Picture.Opacity = (float) Math.Clamp(opacity, 0, 1);
    }

    private static double EaseOutBack(double t)
    {
        const double overshoot = 1.70158;
        var u = t - 1;
        return 1 + ((overshoot + 1) * u * u * u) + (overshoot * u * u);
    }

    #endregion

    #region Types

    public class Popup(MapEntity entity, SceneSprite sprite, Point start)
    {
        public MapEntity Entity => entity;

        public SceneSprite Sprite => sprite;

        public Point Start => start;

        public int Age { get; set; }

        // where it stands in a row of popups from the same moment, in map pixels from the middle
        public double OffsetX { get; set; }
    }

    #endregion
}
