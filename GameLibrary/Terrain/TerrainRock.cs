namespace GameLibrary.Terrain;

/// <summary>
/// A rock to draw cliffs and walls with: its texture and the one that shows in patches over it, if any.
/// </summary>
public sealed record TerrainRock(TerrainTexture Texture, TerrainTexture? Patches);
