using GameEngine.Services.GameState;
using GameEngine.Systems;
using GameLibrary.Models.Locations;

namespace GameEngine.Services.Talk;

/// <summary>
/// The location tags on where the player is (DialogueSystem.md 3.4): the map's own, those of every area the player's feet
/// are in, and those a page turned on with Location Tag. Tags are matched ignoring capitals.
/// </summary>
public class LocationTagService(IGameStateService gameStateService, HitboxSystem hitboxSystem)
{
    public IReadOnlySet<string> Current()
    {
        var tags = new HashSet<string>(gameStateService.LocationTagsAdded, LocationTags.Comparer);
        if (gameStateService.ActiveMap is { } map) tags.UnionWith(map.Tags);

        if (gameStateService.Player is { } player && hitboxSystem.Main(player) is { } feet)
        {
            foreach (var area in gameStateService.MapAreas.Where(x => x.Tags.Count > 0 && hitboxSystem.Overlaps(feet, x))) tags.UnionWith(area.Tags);
        }

        return tags;
    }

    public bool IsOn(string? tag) => !string.IsNullOrWhiteSpace(tag) && Current().Contains(tag.Trim());
}
