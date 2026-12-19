using GameLibrary.Services.GameData;
using MercuryLibrary.ImageComponents;

namespace GameEngine.Scenes;

/// <summary>
/// The heights of the map that's up (Graphics\Maps\Height\map{id}.png), if it has any: who is in front is decided by
/// where everything stands on the ground (see MapDepth). Each map that loads is a new Version, so characters start
/// following its ground afresh.
/// </summary>
public class MapGround(IGameDataService gameDataService)
{
    #region Properties

    public SceneHeights? Heights { get; private set; }

    public int Version { get; private set; }

    public double RowsPerLevel => gameDataService.GameSettings.RowsPerLevel;

    #endregion

    #region Methods

    public void Enter(SceneHeights? heights)
    {
        Heights = heights;
        Version++;
    }

    #endregion
}
