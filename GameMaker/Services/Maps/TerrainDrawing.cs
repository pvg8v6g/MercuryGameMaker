using MercuryLibrary.ImageComponents;

namespace GameMaker.Services.Maps;

/// <summary>
/// A map's terrain as it was last drawn, waiting in the cache until the game is saved. Blocked is where nobody can walk
/// (see MapTerrain). No files, no heights and nothing blocked when nothing is painted.
/// </summary>
public sealed record TerrainDrawing(string? CliffsPath, string? HeightPath, SceneHeights? Heights, bool[] Blocked);
