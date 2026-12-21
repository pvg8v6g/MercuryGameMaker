using System.Numerics;
using System.Runtime.CompilerServices;
using GameLibrary.Enumerations;
using GameLibrary.Models.GameMaps;
using MercuryLibrary.ImageComponents;
using Windows.UI;

namespace GameLibrary.Utilities;

/// <summary>
/// Turns the lights placed on a map, and the lights props carry, into MercuryLibrary PointLights drawn at the game's
/// scale. The editor and the game build them the same way, so a light sits where it was placed.
/// </summary>
public static class LightBuilder
{
    #region Constants

    // the day and night tint (a LightMap): over the map, its parallax and everyone on it, under the lights
    public const int TintZ = 150;

    // with the light layers, over the tint, so each light pushes the darkness back and glows over the scene
    public const int Z = 200;

    // the share of each light also added over the scene, so flames still look hot
    public const float Glow = 0.2f;

    #endregion

    #region Fields

    // where each light stands on the floor and how far up the screen it shows above that (map pixels). Without heights a
    // prop's light is drawn where its flame is, with no elevation, so the PointLight alone can't tell where its foot is;
    // character shadows are thrown away from the foot
    private static readonly ConditionalWeakTable<PointLight, StrongBox<(Vector2 Floor, float Up)>> Footings = [];

    #endregion

    #region Methods

    // where the light stands on the floor (map pixels) and how far above that it shows, for the shadows it throws
    public static (Vector2 Floor, float Up) Footing(PointLight point, double rowsPerLevel) =>
        Footings.TryGetValue(point, out var box) ? box.Value : (new Vector2(point.GroundX, point.GroundY), (float) (point.Elevation * rowsPerLevel));

    // records where a light stands on the floor; a carried light calls it every time it moves
    public static void SetFooting(PointLight point, Vector2 floor, float up) =>
        Footings.AddOrUpdate(point, new StrongBox<(Vector2 Floor, float Up)>((floor, up)));

    // a light placed on the map: X/Y is its spot on the ground, Elevation how many levels above it
    public static PointLight Create(MapLight light, SceneHeights? heights, double rowsPerLevel, double scale)
    {
        var point = new PointLight { Z = Z, Seed = Random.Shared.Next() };
        Update(point, light, heights, rowsPerLevel, scale);
        return point;
    }

    // brings a map light's PointLight up to date after the light was changed or moved in the editor
    public static void Update(PointLight point, MapLight light, SceneHeights? heights, double rowsPerLevel, double scale)
    {
        Apply(point, light, heights, rowsPerLevel, scale);
        point.GroundX = light.X;
        point.GroundY = light.Y;
        point.Elevation = (float) light.Elevation;
        SetFooting(point, new Vector2(light.X, light.Y), (float) (light.Elevation * rowsPerLevel));
    }

    // a light a prop carries. The prop's base (the bottom middle of its picture, placed at baseX/baseY) stands on the
    // ground, and the light shows at its X/Y in the picture. With heights it stands over the base, lifted by how far up the
    // picture it is, so it shows exactly where it was put; without heights it is a flat circle where it shows
    public static PointLight Create(MapLight light, double baseX, double baseY, double frameWidth, double pictureHeight, bool flip,
        SceneHeights? heights, double rowsPerLevel, double scale)
    {
        var point = new PointLight { Z = Z, Seed = Random.Shared.Next() };
        Apply(point, light, heights, rowsPerLevel, scale);
        var x = flip ? frameWidth - light.X : light.X;
        var left = baseX - (frameWidth / 2.0);
        var top = baseY - pictureHeight;
        point.GroundX = (float) (left + x);
        if (heights is not null && rowsPerLevel > 0)
        {
            // the prop stands on the ground at its picture's bottom row, as it does for who is in front (MapDepth)
            var above = Math.Max(0.0, pictureHeight - 1 - light.Y);
            point.GroundY = (float) (baseY - 1);
            point.Elevation = (float) (above / rowsPerLevel);
        }
        else
        {
            point.GroundY = (float) (top + light.Y);
            point.Elevation = 0;
        }

        // either way the prop stands on its picture's bottom row, the light that far up the picture
        SetFooting(point, new Vector2(point.GroundX, (float) (baseY - 1)), (float) Math.Max(0.0, pictureHeight - 1 - light.Y));
        return point;
    }

    // how far a light shows (0 to 1): switched off it doesn't, otherwise like a layer set to show the same way, where
    // lights is the time of day's Lights level (1 at night, and always 1 on a dark map)
    public static float Level(MapLight light, double lights) => !light.IsOn
        ? 0
        : light.Shows switch
        {
            LayerShows.AtNight => (float) lights,
            LayerShows.ByDay => (float) (1.0 - lights),
            _ => 1
        };

    // the colour a map's darkness gives at any hour (white when it has none)
    public static Color Darkness(GameMap map) => map.Darkness <= 0
        ? Microsoft.UI.Colors.White
        : Models.TimeOfDay.TimeOfDaySettings.Lerp(Microsoft.UI.Colors.White, map.DarknessColor.ToColorOr(GameMap.DefaultDarknessColor.ToColor()), map.Darkness);

    // the darker of two tints, channel by channel
    public static Color Darker(Color a, Color b) => Color.FromArgb(255, Math.Min(a.R, b.R), Math.Min(a.G, b.G), Math.Min(a.B, b.B));

    #endregion

    #region Private Methods

    private static void Apply(PointLight point, MapLight light, SceneHeights? heights, double rowsPerLevel, double scale)
    {
        point.ScaleX = (float) scale;
        point.ScaleY = (float) scale;
        point.Radius = (float) light.Radius;
        point.Color = light.Color.ToColorOr(Microsoft.UI.Colors.White);
        point.Intensity = (float) light.Intensity;
        point.Softness = (float) light.Softness;
        point.Flicker = (float) light.Flicker;
        point.FlickerSpeed = (float) light.FlickerSpeed;
        point.CastsShadows = light.CastsShadows;
        point.ConeWidth = (float) light.ConeWidth;
        point.ConeDirection = (float) light.ConeDirection;
        point.Heights = heights;
        point.RowsPerUnit = (float) rowsPerLevel;
    }

    #endregion
}
