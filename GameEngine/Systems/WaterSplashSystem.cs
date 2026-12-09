using GameEngine.Models;
using GameEngine.Scenes;
using GameLibrary.Models.Modules;
using GameLibrary.Services.GameData;

namespace GameEngine.Systems;

/// <summary>
/// Splashes in the map's water from whoever walks in it, the player and everyone else: small rings with each step while
/// their feet are in the water, a little bigger the deeper it is, and a bigger one stepping in from the bank. Runs after
/// the hitboxes have moved, so it reads where the feet are now.
/// </summary>
public class WaterSplashSystem(IGameDataService gameDataService, HitboxSystem hitboxSystem, MapWater mapWater) : IEntitySystem
{
    #region Constants

    // map pixels walked between steps
    private const double Stride = 14;

    // shallower than this (levels) the feet are only wet, no rings
    private const float Wading = 0.03f;

    #endregion

    #region Methods

    public void Update(MapEntity entity)
    {
        if (!mapWater.HasWater || entity.IsErased || entity.GetModule<PositionModule>() is null) return;
        if (hitboxSystem.Main(entity) is not { } feet) return;

        // the middle of the feet, in unscaled map pixels like the water
        var scale = gameDataService.ScaleFactor;
        var x = (feet.X + (feet.Width / 2.0)) / scale;
        var y = (feet.Y + (feet.Height / 2.0)) / scale;
        var state = entity.State<WaterSplashState>();
        if (state.Placed is not { } last)
        {
            state.Placed = (x, y);
            state.InWater = mapWater.DepthAt((float) x, (float) y) > Wading;
            return;
        }

        var moved = Math.Sqrt(((x - last.X) * (x - last.X)) + ((y - last.Y) * (y - last.Y)));

        // a jump across the map (a transfer, a page placing it) isn't a step
        if (moved > Stride * 4)
        {
            state.Placed = (x, y);
            state.Walked = 0;
            state.InWater = mapWater.DepthAt((float) x, (float) y) > Wading;
            return;
        }

        state.Placed = (x, y);
        state.Walked += moved;
        var depth = mapWater.DepthAt((float) x, (float) y);
        var inWater = depth > Wading;
        if (inWater && !state.InWater)
        {
            mapWater.Splash((float) x, (float) y, 0.45f);
            state.Walked = 0;
        }
        else if (inWater && state.Walked >= Stride)
        {
            mapWater.Splash((float) x, (float) y, 0.25f + Math.Min(0.25f, depth * 0.4f));
            state.Walked = 0;
        }

        state.InWater = inWater;
    }

    #endregion
}

/// <summary>Where an entity's feet were and how far it has walked since its last splash.</summary>
public class WaterSplashState
{
    public (double X, double Y)? Placed { get; set; }

    public double Walked { get; set; }

    public bool InWater { get; set; }
}
