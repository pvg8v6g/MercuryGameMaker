using Windows.Foundation;
using GameLibrary.Enumerations;
using GameLibrary.Models.Areas;
using GameLibrary.Models.GameMaps;
using GameLibrary.Utilities;
using GameMaker.UX.Models.MainPage;
using MercuryLibrary.ImageComponents;

namespace GameMaker.UX.Utilities;

/// <summary>
/// Fills the editor's canvas with everything on a map, drawn the way the game draws it: the map images and
/// environments at their layer z, then the characters and props sorted by where they stand.
/// </summary>
public static class MapSceneBuilder
{
    #region Methods

    public static void Build(
        MapScene scene,
        IEnumerable<MapLayerModel> layers,
        IEnumerable<MapEnvironmentModel> environments,
        IEnumerable<MapEntityModel> entities,
        IEnumerable<MapPropModel> props,
        IEnumerable<Water> waters,
        IEnumerable<(MapArea Area, Waterfall Falls)> falls,
        SceneHeights? heights,
        LightMap? lightMap,
        IEnumerable<PointLight> lights,
        Func<MapLight, float> lightsLevel,
        double rowsPerLevel,
        IReadOnlyList<MapArea> areas,
        double mapWidth,
        double mapHeight,
        int tileSize)
    {
        foreach (var layer in layers) scene.AddImage(layer.Layer, layer.ImagePath);
        foreach (var environment in environments) AddEnvironment(scene, environment, mapWidth, mapHeight);
        foreach (var water in waters) scene.AddDrawn(water, water.Z);
        foreach (var (area, waterfall) in falls)
        {
            scene.AddDrawn(waterfall, WaterBuilder.FallsZ, area.OffsetX, area.OffsetY);
            if (area.ShowMist) scene.AddPlacedBy(waterfall.Mist, WaterBuilder.SprayZ);
        }

        // on a map with heights the ground art hides whoever stands behind it, as in the game
        if (MapDepth.Create(heights, rowsPerLevel, 1.0) is { } depth) scene.AddDrawn(depth, MapDepth.Z);

        // the night (or a dark map's darkness) over everything, pushed back by the lights placed on the map
        if (lightMap is not null) scene.AddDrawn(lightMap, LightBuilder.TintZ);
        foreach (var light in lights) scene.AddDrawn(light, LightBuilder.Z);

        foreach (var entity in entities)
        {
            entity.Picture = null;
            if (entity.Sprite is not { ImagePath: { } path, Rect: { } rect }) continue;
            var (x, y) = EntitySpritePosition(entity, rect, tileSize);
            entity.Picture = scene.Add(path, x, y, entity.DrawZ, rect);

            // they stand where the game starts them: the ground under their feet, near their level
            if (heights is null) continue;
            var feetY = (float) (entity.Y + tileSize - 1);
            var standing = MapDepth.Start(heights, (float) (entity.X + (tileSize / 2.0)), feetY, (int) Math.Round(entity.Z), rowsPerLevel);
            entity.Picture.GroundRow = MapDepth.GroundRow(feetY, standing, rowsPerLevel);
        }

        // props stand with the characters (same z) sorted by their base, flat props sit just under everyone and underwater
        // props lie on the underlayment, under the ground and the water (on a map with heights, on the ground's river bed
        // under the water). An animated prop shows its first frame
        var underlaymentZ = heights is not null
            ? WaterBuilder.UnderwaterPropZ
            : layers.FirstOrDefault(x => x.Layer.Type == MapLayerType.Underlayment)?.Layer.Z ?? MapLayer.Defaults(MapLayerType.Underlayment).Z;
        foreach (var prop in props)
        {
            var z = prop.Prop.Underwater ? underlaymentZ : prop.Prop.Flat ? -0.5 : 0.0;
            prop.Picture = scene.Add(prop.ImagePath, prop.X, prop.Y, z, new Rect(0, 0, prop.ImageWidth, prop.ImageHeight),
                sortBottom: prop.Prop.Flat && !prop.Prop.Underwater ? null : prop.SortBottom);

            // on a map with heights a prop stands on the ground at its base, as in the game
            if (heights is not null && !prop.Prop.Underwater)
            {
                var baseX = prop.Placed.X;
                var baseY = prop.Placed.Y;
                var level = prop.Placed.Level ?? MapDepth.SurfaceLevel(areas, baseX, baseY);
                var standing = MapDepth.Start(heights, (float) baseX, (float) baseY - 1, level, rowsPerLevel);
                prop.Picture.GroundRow = MapDepth.GroundRow((float) baseY - 1, standing, rowsPerLevel);
            }
            // the lights the prop carries, where they show in its picture
            foreach (var light in prop.Prop.Lights)
            {
                var point = LightBuilder.Create(light, prop.Placed.X, prop.Placed.Y, prop.ImageWidth, prop.ImageHeight, prop.Placed.Flip, heights, rowsPerLevel, 1.0);
                point.Intensity = (float) light.Intensity * lightsLevel(light);
                scene.AddDrawn(point, LightBuilder.Z);
            }

            if (prop.HeldWaterPath is null) continue;
            prop.Picture.HeldWaterPath = prop.HeldWaterPath;
            prop.Picture.HeldWaterLevel = prop.HeldWaterLevel;
            prop.Picture.HeldWaterStyle = WaterBuilder.Style(prop.Prop.WaterStyle);
        }
    }

    // sprites stand on the bottom center of their tile so tall characters overlap the tile above
    public static (double x, double y) EntitySpritePosition(MapEntityModel entity, Rect rect, int tileSize)
    {
        return (entity.X + ((tileSize - rect.Width) / 2.0), entity.Y + tileSize - rect.Height);
    }

    #endregion

    #region Private Methods

    // the first frame repeated until it covers the whole map, each tile cut by its part of the map's mask
    private static void AddEnvironment(MapScene scene, MapEnvironmentModel environment, double mapWidth, double mapHeight)
    {
        var (width, height) = environment.FrameSize;
        if (environment.FramePaths.Length == 0 || width <= 0 || height <= 0) return;

        for (var y = 0.0; y < mapHeight; y += height)
        {
            for (var x = 0.0; x < mapWidth; x += width)
            {
                if (scene.AddImage(environment.Environment, environment.FramePaths[0], x, y) is not { } tile || environment.MaskPath is null) continue;
                tile.MaskPath = environment.MaskPath;
                tile.MaskViewport = new Rect(x, y, width, height);
            }
        }
    }

    #endregion
}
