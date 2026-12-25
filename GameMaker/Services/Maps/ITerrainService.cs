using GameLibrary.Models.GameMaps;

namespace GameMaker.Services.Maps;

/// <summary>
/// Draws the cliffs and heights of the maps painted with the Terrain tool, and writes them to the game when it's saved:
/// Graphics\Maps\Cliffs\map{id}.png and Graphics\Maps\Height\map{id}.png.
/// </summary>
public interface ITerrainService
{
    // the rock textures in Graphics\Terrain, by name
    string[] RockTextures();

    // the map's terrain as drawn since the editor opened, null when it hasn't been
    TerrainDrawing? Drawing(GameMap map);

    // the map already has cliff or height pictures that weren't painted here (rendered art): they must never be replaced
    bool HasOwnArt(GameMap map);

    // the map has something painted but no pictures of it (a copied map, a changed id)
    bool NeedsDrawing(GameMap map);

    // draws the map's terrain. False when a newer call for the same map took over
    Task<bool> Draw(GameMap map);

    // waits for any drawing still going on
    Task Finish();

    // saving, in two steps: marks the ids the pictures will be saved under before the maps are written, then writes them
    void Claim();

    void Write();
}
