using System.Numerics;
using GameEngine.Models;
using GameEngine.Services.GameState;
using GameLibrary.Enumerations;
using GameLibrary.Services.GameData;
using GameLibrary.Utilities;
using MercuryLibrary.ImageComponents;

namespace GameEngine.Scenes;

/// <summary>
/// The props of the map that's up that take part in the water.
/// Holding water (a trough): Set Prop Water eases every prop with one name to a new fill over a number of updates, and
/// the fill is kept in the game state (and the save) by map and name, like a body of water's level.
/// Standing in water (a post): wherever its base is in water, the part under the surface is drawn again under the water
/// so the water tints it, and the cut follows the level as the water drains or fills.
/// Floating (a barrel): the same cut at its draft once the water carries it, and it bobs and sways with the current.
/// </summary>
public class MapPropWater(IGameStateService gameStateService, IGameDataService gameDataService, MapWater mapWater)
{
    #region Fields

    private readonly List<WaterProp> _props = [];
    private readonly Dictionary<string, FillChange> _changes = [];
    private Guid _map;
    private double _seconds;

    #endregion

    #region Methods

    // where Set Prop Water keeps a fill, by map and prop name
    public static string Key(Guid map, string name) => $"{map}/{name.Trim()}";

    public bool IsChanging(string name) => _changes.ContainsKey(name.Trim());

    // a map just loaded: each named prop that holds water starts as full as a page left it, if one did
    public void Enter(Guid map, IEnumerable<WaterProp> props)
    {
        _map = map;
        _changes.Clear();
        _props.Clear();
        _props.AddRange(props);
        foreach (var prop in _props.Where(x => x.Held is not null && !string.IsNullOrWhiteSpace(x.Name)))
        {
            if (gameStateService.PropWaterFills.TryGetValue(Key(map, prop.Name!), out var fill)) prop.SetFill(fill);
        }

        Update(0);
    }

    // Set Prop Water: props on the map that's up ease there over this many updates, ones on any other map just keep it
    public void Change(Guid map, string name, double fill, int updates)
    {
        name = name.Trim();
        fill = Math.Clamp(fill, 0, 1);
        gameStateService.PropWaterFills[Key(map, name)] = fill;
        if (map != _map) return;

        var props = _props.Where(x => x.Held is not null && string.Equals(x.Name?.Trim(), name, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (props.Length == 0) return;

        if (updates <= 0)
        {
            foreach (var prop in props) prop.SetFill(fill);
            _changes.Remove(name);
            return;
        }

        _changes[name] = new FillChange([.. props.Select(x => (x, x.Fill))], fill, updates);
    }

    // one update: fills ease in and out, props standing or floating in water follow it
    public void Update(double milliseconds)
    {
        _seconds += milliseconds / 1000.0;
        foreach (var (name, change) in _changes.ToArray())
        {
            change.Elapsed++;
            var t = (double) change.Elapsed / change.Updates;
            var eased = t * t * (3 - (2 * t));
            foreach (var (prop, from) in change.Props) prop.SetFill(from + ((change.To - from) * eased));
            if (change.Elapsed >= change.Updates) _changes.Remove(name);
        }

        var scale = gameDataService.ScaleFactor;
        foreach (var prop in _props.Where(x => x.Mode is PropWater.StandsInWater or PropWater.Floats))
        {
            var floats = prop.Mode == PropWater.Floats;
            var depth = mapWater.HasWater ? mapWater.WadingDepth(prop.BaseX, prop.BaseY - 1, prop.Level) : 0;
            var offset = floats && PropWaterMotion.IsAfloat(depth, prop.Draft)
                ? PropWaterMotion.FloatOffset(_seconds, mapWater.FlowAt(prop.BaseX, prop.BaseY - 1), prop.Phase)
                : Vector2.Zero;
            prop.Sprite.X = prop.PlacedX + (offset.X * scale);
            prop.Sprite.Y = prop.PlacedY + (offset.Y * scale);
            prop.Cut(PropWaterMotion.Waterline((float) prop.Sprite.Height, depth, floats, prop.Draft), mapWater.UnderwaterZ);
        }
    }

    // the copies of the parts under the water, drawn before the water
    public IEnumerable<SceneSprite> Sprites() => _props.Select(x => x.Under).OfType<SceneSprite>();

    #endregion

    #region Types

    private sealed class FillChange((WaterProp Prop, double From)[] props, double to, int updates)
    {
        public (WaterProp Prop, double From)[] Props => props;

        public double To => to;

        public int Updates => updates;

        public int Elapsed { get; set; }
    }

    #endregion
}

/// <summary>
/// One placed prop that takes part in the water. Base is the bottom middle of its picture in unscaled map pixels,
/// Placed is where its sprite sits (scaled), so a floating one can move away from it and back.
/// </summary>
public sealed class WaterProp(SceneSprite sprite, PropWater mode)
{
    #region Properties

    public SceneSprite Sprite => sprite;

    public PropWater Mode => mode;

    public string? Name { get; init; }

    public PropWaterData? Held { get; init; }

    public double Fill { get; private set; }

    public float BaseX { get; init; }

    public float BaseY { get; init; }

    public int Level { get; init; }

    public double PlacedX { get; init; }

    public double PlacedY { get; init; }

    public float Draft { get; init; }

    public double Phase { get; init; } = Random.Shared.NextDouble();

    // the copy of the part under the water while some of it is
    public SceneSprite? Under { get; private set; }

    #endregion

    #region Methods

    public void SetFill(double fill)
    {
        Fill = Math.Clamp(fill, 0, 1);
        if (Held is not null) sprite.Picture.HeldWaterLevel = Held.LevelFor(Fill);
    }

    // cuts the picture at the waterline (a row down from its top), none shows it whole. The part below is drawn at the z
    // given, just before the water
    public void Cut(float? line, int underZ)
    {
        var picture = sprite.Picture;
        if (line is null)
        {
            picture.Waterline = null;
            Under = null;
            return;
        }

        var width = PropWaterMotion.CutWidth((float) sprite.Width);
        Under ??= new SceneSprite(new PictureBox { WaterlineSide = WaterlineSide.Below });
        var under = Under.Picture;
        under.Z = underZ;
        under.ImagePath = picture.ImagePath;
        under.ScaleX = picture.ScaleX;
        under.ScaleY = picture.ScaleY;
        under.Viewport = picture.Viewport;
        Under.X = sprite.X;
        Under.Y = sprite.Y;
        Under.Width = sprite.Width;
        Under.Height = sprite.Height;
        Under.SortY = sprite.SortY;
        picture.WaterlineSide = WaterlineSide.Above;
        foreach (var cut in (PictureBox[]) [picture, under])
        {
            cut.Waterline = line;
            cut.WaterlineWidth = width;
            cut.WaterlineCurve = width * Water.ContactSquash / 4;
        }
    }

    #endregion
}
