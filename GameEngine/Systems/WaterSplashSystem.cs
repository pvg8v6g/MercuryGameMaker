using GameEngine.Models;
using GameEngine.Scenes;
using GameLibrary.Models.Modules;
using GameLibrary.Services.GameData;

namespace GameEngine.Systems;

/// <summary>
/// A splash in the map's water when anyone (the player or anyone else) steps in from the bank. While they wade, the
/// water rings them and its ripples come off them (CharacterImageSystem), so their steps don't splash. Runs after the
/// hitboxes have moved, so it reads where the feet are now.
/// </summary>
public class WaterSplashSystem(IGameDataService gameDataService, HitboxSystem hitboxSystem, MapWater mapWater) : IEntitySystem
{
    #region Constants

    // further than this (map pixels) in one update is a jump across the map, not walking in
    private const double Jump = 56;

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
            state.InWater = Depth(entity, x, y) > Wading;
            return;
        }

        var moved = Math.Sqrt(((x - last.X) * (x - last.X)) + ((y - last.Y) * (y - last.Y)));

        // a jump across the map (a transfer, a page placing it) isn't stepping in
        state.Placed = (x, y);
        var inWater = Depth(entity, x, y) > Wading;
        if (moved <= Jump && inWater && !state.InWater) mapWater.Splash((float) x, (float) y, 0.45f);
        state.InWater = inWater;
    }

    // up on a bridge over the water isn't in it
    private float Depth(MapEntity entity, double x, double y)
    {
        return mapWater.WadingDepth((float) x, (float) y, entity.GetModule<PositionModule>()!.Z);
    }

    #endregion
}

/// <summary>Where an entity's feet were and whether they were in the water.</summary>
public class WaterSplashState
{
    public (double X, double Y)? Placed { get; set; }

    public bool InWater { get; set; }
}
