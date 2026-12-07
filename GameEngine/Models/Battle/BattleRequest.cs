using GameEngine.Models;
using GameLibrary.Models.GameMaps;
using GameLibrary.Models.Troops;

namespace GameEngine.Models.Battle;

/// <summary>
/// Initiate Battle asked for a fight: the troop, the battle map it's fought on, and whether it can be fled or lost.
/// The scene picks it up on its next update, plays the battle transition and loads the battle. Toucher is the entity
/// whose page started the fight, and Touched says the page was started by touching (so the party can be ambushed): the
/// transition starts where the two touched.
/// </summary>
public record BattleRequest(Troop Troop, GameMap BattleMap, MapEntity? Toucher = null, bool Touched = false);
