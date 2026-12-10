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

    // what's under the water of someone wading in it, drawn just before the water so the water tints it
    public const int UnderwaterZ = Z - 1;

    #endregion

    #region Methods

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
        falls.Mist.Density = (float) Math.Max(area.MistDensity, 0);

        // the water at the middle of its foot is the water it pours into
        var footX = area.OffsetX + (area.Width / 2.0);
        var footY = area.OffsetY + area.Height - 1;
        var pool = map.Areas.FirstOrDefault(x => IsWater(x) && footX >= x.OffsetX && footX < x.OffsetX + x.Width && footY >= x.OffsetY && footY < x.OffsetY + x.Height);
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
    // has no water areas
    public static IReadOnlyList<(WaterLook Look, Water Water)> Create(GameMap map, double mapWidth, double mapHeight, double scale)
    {
        return
        [
            .. Looks(map).Select(look =>
            {
                var water = new Water { Z = Z };
                Apply(water, map, look, mapWidth, mapHeight, scale);
                water.DryOut();
                return (look, water);
            })
        ];
    }

    // brings one look's water up to date with the map's water areas of that look, each body at the level the editor gave it
    public static void Apply(Water water, GameMap map, WaterLook look, double mapWidth, double mapHeight, double scale)
    {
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
        _ => WaterStyle.Sea
    };

    #endregion

    #region Private Methods

    private static WaterRegion Region(MapArea area)
    {
        var bounds = new Rect(area.OffsetX, area.OffsetY, area.Width, area.Height);
        return new WaterRegion(bounds, (float) (area.Level - area.WaterDepth), area.Level, Flow(area.FlowDirection, area.FlowSpeed), (float) area.ShoreWidth,
            Body(area), (float) Math.Clamp(area.WaterRoughness, 0, 1));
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
