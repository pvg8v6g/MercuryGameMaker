using GameLibrary.Models.GameMaps;

namespace GameMaker.Services.Testing;

/// <summary>
/// Plays a map in the game engine from the editor.
/// </summary>
public interface ITestLaunchService
{
    // the engine is built and copied next to the editor
    bool CanLaunch { get; }

    // saves the game (the engine plays the saved files), then opens the map at its test spawn
    Task Launch(GameMap map, bool windowed);

    // saves the game, then fights the troop on its battle map with the actor leading and the arte on its first key. The
    // troop's enemies and the rest of the party are dummies that never act or fall
    Task LaunchArteTest(Guid arte, Guid troop, Guid actor, bool windowed);
}
