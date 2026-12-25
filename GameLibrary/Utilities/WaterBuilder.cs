using System.Numerics;
using Windows.Foundation;
using GameLibrary.Enumerations;
using GameLibrary.Models.Areas;
using GameLibrary.Models.GameMaps;
using MercuryLibrary.ImageComponents;

namespace GameLibrary.Utilities;

/// <summary>
/// How a water area looks: its style and whether it has shoreline ripples. A map's water areas with the same look are
/// drawn as one water, so a map with a clear river and a murky swamp draws two.
/// </summary>
public sealed record WaterLook(WaterStylePreset Style, bool ShowRipples);

/// <summary>
/// Turns a map's water areas into the water the canvas draws, the same way in the game and in the editor. Each water area
/// becomes a stretch of water whose banks are at the area's level and whose floor is its depth below them, running its
/// flow direction at its speed, with a sloping shore of its shore width, its own water level, style and ripples. Water
/// areas with the same name are one body of water: they share their level, style and ripples, and fill and drain
/// together. Everything about the water is on the areas; the map has no water settings.
/// </summary>
public static class WaterBuilder
{
    #region Constants

    // drawn above the underlayment (-300) and the underwater props on it, under the ground (-100)
    public const int Z = -200;

    // the drops splashes throw up and a waterfall's mist, over the characters (0) and under the parallax (100)
    public const int SprayZ = 90;

    // waterfalls pour down the cliff faces, over the ground (-100) and under the characters
    public const int FallsZ = -50;

    // how far a waterfall's mist puffs wander from where they rise, map pixels (the library's default for the mist)
    private const double MistRadius = 16.0;

    // what's under the water of someone wading in it, drawn just before the water so the water tints it
    public const int UnderwaterZ = Z - 1;

    // a map with heights (Graphics\Maps\Height\map{id}.png) has its river beds painted in the ground art, so its water
    // is drawn over the ground (-100) and fills the beds up to the level. Still under flat props (-0.5) and waterfalls
    public const int OverGroundZ = -90;

    // underwater props on a map with heights lie on the ground's river bed, just under the wading cut and the water
    public const int UnderwaterPropZ = OverGroundZ - 2;

    #endregion

    #region Fields

    // the library's sea matched to how the island's art is painted: even green shallows with no bright rim or band,
    // turning to black between DeepStart and DeepEnd
    private static readonly WaterStyle Sea = WaterStyle.Sea with
    {
        Tint = new Vector3(0.4219f, 0.3674f, 0.3067f),
        ShoreBrightness = 1.0f,
        BandContrast = 0.0f,
        BandTint = Vector3.One,
        DeepColor = Vector3.Zero,
        DeepStart = 0.34f,
        DeepEnd = 0.52f,
        EdgeSoftness = 0.1f,
        SurfaceColor = new Vector3(0.0674f, 0.1857f, 0.2128f)
    };

    #endregion

    #region Methods

    // where a map's heights are: a PNG the size of the map whose red and green hold a 16-bit height (red the high byte),
    // read by MercuryLibrary's SceneHeights. A map with no file has no heights and its water is drawn as before
    public static string HeightPath(string graphicsDirectory, int mapId) => Path.Combine(graphicsDirectory, "Maps", "Height", $"map{mapId}.png");

    // the map's heights, null when it has none
    public static Task<SceneHeights?> LoadHeights(string graphicsDirectory, int mapId) => SceneHeights.LoadAsync(HeightPath(graphicsDirectory, mapId));

    // where the water is drawn: under the ground as always, over it when the map has heights
    public static int WaterZ(SceneHeights? heights) => heights is null ? Z : OverGroundZ;

    public static bool IsWater(MapArea area) => area.AreaType == MapAreaType.Water && area.Width > 0 && area.Height > 0;

    public static bool HasWater(GameMap map) => map.Areas.Any(IsWater);

    public static bool IsWaterfall(MapArea area) => area.AreaType == MapAreaType.Waterfall && area.Width > 0 && area.Height > 0;

    // the map's waterfall areas, each drawn as a waterfall at the game's scale, its mist ready to be drawn too, and its
    // falling water heaving the water it lands in
    public static IReadOnlyList<(MapArea Area, Waterfall Falls)> CreateFalls(GameMap map, IReadOnlyList<(WaterLook Look, Water Water)> waters, double scale)
    {
        return
        [
            .. map.Areas.Where(IsWaterfall).Select(area =>
            {
                var falls = new Waterfall { Z = FallsZ };
                falls.Mist.Z = SprayZ;
                ApplyFalls(falls, map, area, waters, scale);
                return (area, falls);
            })
        ];
    }

    // brings a waterfall up to date with its area: the area's top edge is the lip and it falls the area's height
    public static void ApplyFalls(Waterfall falls, GameMap map, MapArea area, IReadOnlyList<(WaterLook Look, Water Water)> waters, double scale)
    {
        falls.Width = area.Width;
        falls.Height = area.Height;
        falls.ScaleX = (float) scale;
        falls.ScaleY = (float) scale;
        falls.Strength = (float) Math.Clamp(area.FallStrength, 0, 1);
        falls.Speed = (float) Math.Max(area.FallSpeed, 0);
        falls.Approach = (float) Math.Max(area.FallApproach, 0);
        falls.Mist.Density = (float) Math.Max(area.MistDensity, 0);
        var white = (byte) Math.Round(160 + (95 * Math.Clamp(area.MistBrightness, 0, 1)));
        falls.Mist.Color = Windows.UI.Color.FromArgb(255, (byte) (white - 6), white, white);
        falls.Mist.Puffs = Math.Max(area.MistPuffs, 1);

        // the mist's puffs are drawn in screen pixels (the waterfall only scales where they rise from and how wide), so
        // their sizes and distances are scaled here, or the game's mist is smaller and flatter than the editor's
        falls.Mist.PuffSize = (float) (Math.Max(area.MistPuffSize, 1) * scale);
        falls.Mist.Radius = (float) (MistRadius * scale);
        falls.Mist.Rise = (float) (Math.Max(area.MistRise, 0) * scale);
        falls.Mist.Duration = (float) Math.Max(area.MistLife, 0.1);
        falls.Mist.Drift = (float) (area.MistDrift * scale);
        falls.MistOffsetY = (float) area.MistHeight;
        falls.MistSpread = (float) Math.Max(area.MistSpread, 0.1);

        // a shaped waterfall falls from the top of its box and only shows inside its shape
        falls.Clip = Clip(area);

        // the water at the middle of its foot is the water it pours into
        var footX = area.OffsetX + (area.Width / 2.0);
        var footY = area.OffsetY + area.Height - 1;
        var pool = map.Areas.FirstOrDefault(x => IsWater(x) && x.Contains(footX, footY));
        falls.ChopInto = pool is null ? null : waters.FirstOrDefault(x => x.Look == Look(pool)).Water;
    }

    // the body of water an area belongs to: its name, or one of its own when it has none
    public static string Body(MapArea area) => string.IsNullOrWhiteSpace(area.Name) ? $"#{area.Id}" : area.Name.Trim();

    public static WaterLook Look(MapArea area) => new(area.WaterStyle, area.ShowRipples);

    // every body of water on the map with its level (the first of its areas' levels), in the order the areas were drawn
    public static IReadOnlyList<(string Body, double Level)> Bodies(GameMap map)
    {
        return [.. map.Areas.Where(IsWater).GroupBy(Body).Select(x => (x.Key, x.First().WaterLevel))];
    }

    // the looks the map's water areas have, one water is drawn for each
    public static IReadOnlyList<WaterLook> Looks(GameMap map) => [.. map.Areas.Where(IsWater).Select(Look).Distinct()];

    // the map's water, one for each look, sized to the map (pixels) and drawn at the game's scale. Empty when the map
    // has no water areas. With the map's heights the water fills the ground below each area's level
    public static IReadOnlyList<(WaterLook Look, Water Water)> Create(GameMap map, double mapWidth, double mapHeight, double scale, SceneHeights? heights)
    {
        return
        [
            .. Looks(map).Select(look =>
            {
                var water = new Water { Z = WaterZ(heights) };
                Apply(water, map, look, mapWidth, mapHeight, scale, heights);
                water.DryOut();
                return (look, water);
            })
        ];
    }

    // brings one look's water up to date with the map's water areas of that look, each body at the level the editor gave it.
    // With heights, a water area fills every pixel inside it whose ground is below the level, raised ground included
    public static void Apply(Water water, GameMap map, WaterLook look, double mapWidth, double mapHeight, double scale, SceneHeights? heights)
    {
        water.Heights = heights;
        water.Z = WaterZ(heights);
        var areas = map.Areas.Where(x => IsWater(x) && Look(x) == look).ToArray();
        water.Width = (float) mapWidth;
        water.Height = (float) mapHeight;
        water.ScaleX = (float) scale;
        water.ScaleY = (float) scale;
        water.Regions = [.. areas.Select(Region)];
        water.Style = Style(look.Style);
        water.ShowRipples = look.ShowRipples;
        water.ClearLevels();
        foreach (var body in areas.GroupBy(Body)) water.SetLevel(body.Key, (float) body.First().WaterLevel);
    }

    public static WaterStyle Style(WaterStylePreset preset) => preset switch
    {
        WaterStylePreset.ClearRiver => WaterStyle.ClearRiver,
        WaterStylePreset.CavePool => WaterStyle.CavePool,
        WaterStylePreset.Swamp => WaterStyle.Swamp,
        WaterStylePreset.Dam => WaterStyle.Dam,
        _ => Sea
    };

    // a shaped area's corners from its top left, times the scale it's drawn at (a heat haze is sized in the game's pixels).
    // None for a rectangle
    public static Vector2[]? Clip(MapArea area, double scale = 1.0)
    {
        return area.IsShaped ? [.. area.Points.Select(p => new Vector2((float) (p.X * scale), (float) (p.Y * scale)))] : null;
    }

    #endregion

    #region Private Methods

    // a shaped area's water is only inside its shape, its shore sloping in from the shape's edge
    private static WaterRegion Region(MapArea area)
    {
        var bounds = new Rect(area.OffsetX, area.OffsetY, area.Width, area.Height);
        Vector2[]? outline = area.IsShaped ? [.. area.Outline().Select(p => new Vector2((float) p.X, (float) p.Y))] : null;
        return new WaterRegion(bounds, (float) (area.Level - area.WaterDepth), area.Level, Flow(area.FlowDirection, area.FlowSpeed), (float) area.ShoreWidth,
            Body(area), (float) Math.Clamp(area.WaterRoughness, 0, 1), outline);
    }

    // pixels a second the way it runs, north is up the screen
    private static Vector2 Flow(FlowDirection direction, double speed)
    {
        var (x, y) = direction switch
        {
            FlowDirection.North => (0.0, -1.0),
            FlowDirection.NorthEast => (0.7071, -0.7071),
            FlowDirection.East => (1.0, 0.0),
            FlowDirection.SouthEast => (0.7071, 0.7071),
            FlowDirection.South => (0.0, 1.0),
            FlowDirection.SouthWest => (-0.7071, 0.7071),
            FlowDirection.West => (-1.0, 0.0),
            FlowDirection.NorthWest => (-0.7071, -0.7071),
            _ => (0.0, 0.0)
        };
        return new Vector2((float) (x * speed), (float) (y * speed));
    }

    #endregion
}
