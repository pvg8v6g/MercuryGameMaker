namespace GameLibrary.Models.GameMaps;

/// <summary>
/// One of the rocks a map's cliffs and walls are painted with: its texture and the one that shows in patches over it
/// (empty for none), by file name in Graphics\Terrain without the extension.
/// </summary>
public sealed record MapRock(string Rock, string Patches);
