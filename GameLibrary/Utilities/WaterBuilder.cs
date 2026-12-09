using System.Numerics;
using Windows.Foundation;
using GameLibrary.Enumerations;
using GameLibrary.Models.Areas;
using GameLibrary.Models.GameMaps;
using MercuryLibrary.ImageComponents;

namespace GameLibrary.Utilities;

/// <summary>
/// Turns a map's water areas and water settings into the water the canvas draws, the same way in the game and in the
/// editor. Each water area becomes a stretch of water whose banks are at the area's level and whose floor is its depth
/// below them, running its flow direction at its speed, with a sloping shore of its shore width.
/// </summary>
public static class WaterBuilder
{
    #region Constants

    // drawn above the underlayment (-300) and the underwater props on it, under the ground (-100)
    public const int Z = -200;

    #endregion

    #region Methods

    public static bool IsWater(MapArea area) => area.AreaType == MapAreaType.Water && area.Width > 0 && area.Height > 0;

    public static bool HasWater(GameMap map) => map.Areas.Any(IsWater);

    // the map's water, sized to the map (pixels) and drawn at the game's scale. Null when the map has no water areas
    public static Water? Create(GameMap map, double mapWidth, double mapHeight, double scale)
    {
        if (!HasWater(map)) return null;

        var water = new Water { Z = Z };
        Apply(water, map, mapWidth, mapHeight, scale);
        water.DryOut();
        return water;
    }

    // brings the water up to date with the map's water areas and settings
    public static void Apply(Water water, GameMap map, double mapWidth, double mapHeight, double scale)
    {
        water.Width = (float) mapWidth;
        water.Height = (float) mapHeight;
        water.ScaleX = (float) scale;
        water.ScaleY = (float) scale;
        water.Regions = [.. map.Areas.Where(IsWater).Select(Region)];
        water.Level = (float) map.Water.Level;
        water.Style = Style(map.Water.Style);
        water.ShowRipples = map.Water.ShowRipples;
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
        return new WaterRegion(bounds, (float) (area.Level - area.WaterDepth), area.Level, Flow(area.FlowDirection, area.FlowSpeed), (float) area.ShoreWidth);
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
