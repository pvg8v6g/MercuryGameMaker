using GameLibrary.Enumerations;
using GameLibrary.Models.GameMaps;
using GameLibrary.Services.GameData;
using GameLibrary.Utilities.Collections;

namespace GameEngine.Services.Start;

/// <summary>
/// Decides where the game opens. A real game opens at the game start, the editor's Test button launches
/// the engine with "--test {map guid}" to open that map at its test spawn instead, and the Artes page's Test in Battle
/// with "--test-arte {arte guid} {troop guid} {actor guid}" to open on the troop's battle map, where the battle starts.
/// </summary>
public class StartService(IGameDataService gameDataService) : IStartService
{
    #region Constants

    public const string TestArgument = "--test";

    public const string ArteTestArgument = "--test-arte";

    public const string WindowedArgument = "--windowed";

    #endregion

    #region Fields

    private readonly Guid? _testMap = ReadTestMap();

    #endregion

    #region Properties

    public bool IsTest => _testMap is not null || ArteTest is not null;

    public bool IsWindowed { get; } = Environment.GetCommandLineArgs().Contains(WindowedArgument);

    public ArteTest? ArteTest { get; } = ReadArteTest();

    #endregion

    #region Methods

    public (GameMap Map, SpawnPoint Spawn)? Find()
    {
        var start = gameDataService.GameStart;

        // an arte test opens on the troop's battle map, the leader on the troop's first party spot, and the battle starts there
        if (ArteTest is { } arteTest && gameDataService.Troops.ById(arteTest.TroopId) is { } troop && troop.BattleMapId is { } battleMapId && Playable(battleMapId) is { } battleMap)
        {
            var tile = Math.Max(1, gameDataService.GridSize);
            var spot = troop.PartySpawnPoints.FirstOrDefault();
            return (battleMap, new SpawnPoint { TileX = (spot?.X ?? 0) / tile, TileY = (spot?.Y ?? 0) / tile, Direction = Direction.Up });
        }

        if (_testMap is { } testGuid && Playable(testGuid) is { } testMap)
        {
            // a map without a test spawn falls back to the game start when it is on this map, else the top left tile
            var spawn = testMap.TestSpawn ?? (start.MapGuid == testMap.Guid ? start.Spawn : new SpawnPoint());
            return (testMap, spawn);
        }

        var map = (start.MapGuid is { } guid ? Playable(guid) : null)
                  ?? gameDataService.GameMaps.Where(x => !x.FolderOnly).MinBy(x => x.Id);
        return map is null ? null : (map, start.MapGuid == map.Guid ? start.Spawn : new SpawnPoint());
    }

    #endregion

    #region Private Methods

    private GameMap? Playable(Guid guid) => gameDataService.GameMaps.FirstOrDefault(x => x.Guid == guid && !x.FolderOnly);

    private static Guid? ReadTestMap()
    {
        var args = Environment.GetCommandLineArgs();
        var index = Array.IndexOf(args, TestArgument);
        return index >= 0 && index + 1 < args.Length && Guid.TryParse(args[index + 1], out var guid) ? guid : null;
    }

    private static ArteTest? ReadArteTest()
    {
        var args = Environment.GetCommandLineArgs();
        var index = Array.IndexOf(args, ArteTestArgument);
        if (index < 0 || index + 3 >= args.Length) return null;

        return Guid.TryParse(args[index + 1], out var arte) && Guid.TryParse(args[index + 2], out var troop) && Guid.TryParse(args[index + 3], out var actor)
            ? new ArteTest(arte, troop, actor)
            : null;
    }

    #endregion
}
