using GameEngine.Models;
using GameEngine.Models.Battle;
using GameLibrary.Models.Weathers;
using GameLibrary.Enumerations;
using GameLibrary.Models.Areas;
using GameLibrary.Models.Fighter;
using GameLibrary.Models.GameMaps;

namespace GameEngine.Services.GameState;

public interface IGameStateService
{
    bool IsTransferring { get; set; }

    // a won battle's Victory banner has started: the map is frozen and nobody moves, until the battle ends
    bool IsFrozen { get; set; }

    // set when the player walks off a connected edge, the scene loads the map on its next update
    EdgeTransfer? EdgeTransfer { get; set; }

    GameMap? ActiveMap { get; set; }

    // set by Initiate Battle, the scene starts the battle on its next update
    BattleRequest? BattleRequest { get; set; }

    // the battle being fought, null on the story maps
    ActiveBattle? Battle { get; set; }

    // the enemies the player has inspected (their bestiary entry is filled in), their Life bars show in battle
    HashSet<Guid> InspectedEnemies { get; }

    // how long this game has been played, counted while a map is up; saved with the game
    TimeSpan PlayTime { get; set; }

    // each actor's influence, made at its start value the first time it's needed; saved with the game
    Dictionary<Guid, int> Influence { get; }

    // the conversations played to their end, by Key (capitals ignored), for Seen conditions; saved with the game
    HashSet<string> SeenConversations { get; }

    // the same Keys in the order they were first seen, for an optional "past talks" menu
    List<string> TalkLog { get; }

    // location tags a page turned on (Location Tag), on wherever the player goes until a page turns them off; saved
    HashSet<string> LocationTagsAdded { get; }

    // the talk board's pacing: each character who has had their one new talk, with the chapter variable's value then.
    // Refreshing the board empties it, and a new chapter value lets them talk again; saved with the game
    Dictionary<Guid, string> TalkPacing { get; }

    // seconds the player must still be free on the field before the next skit is offered; saved with the game
    double SkitCooldown { get; set; }

    // the water levels Set Water Level gave bodies of water, by "map/body" (MapWater.Key). A body not in it uses the
    // level the editor gave it; saved with the game
    Dictionary<string, double> WaterLevels { get; }

    // how full Set Prop Water left the props that hold water, by "map/prop name" (MapPropWater.Key). A prop not in it
    // starts as full as the editor says; saved with the game
    Dictionary<string, double> PropWaterFills { get; }

    // what Set Light left named lights as, by "map/light name" (MapDayNight.Key). A light not in it is as the editor
    // made it; saved with the game
    Dictionary<string, LightState> LightStates { get; }

    // the lantern Set Light gave the party's leader, none when they carry nothing; saved with the game
    GameLibrary.Models.GameMaps.MapLight? LeaderLight { get; set; }

    MapEntity? Player { get; set; }

    List<MapEntity> MapEntities { get; }

    List<MapArea> MapAreas { get; }

    // how many of each item (consumable or equipment) the party carries, an item it has none of isn't listed
    Dictionary<Guid, int> Items { get; }

    // the items the page running Change Item has given so far and how many of each, for {received} in dialogue. A new
    // page giving something starts the list again. Not saved: it's read by the same page
    List<(Guid Item, int Amount)> ReceivedItems { get; }

    // the page the received items belong to
    object? ReceivedBy { get; set; }

    int Money { get; set; }

    // the party walking around, in order: the first is the leader the player controls
    List<Guid> ActiveParty { get; }

    // the actors as they are in this game (level, life, equipment, names changed by pages), made from the game data
    // the first time each one is needed
    Dictionary<Guid, Fighter> Actors { get; }

    HashSet<Guid> OwnedParty { get; }

    // the states on each actor outside battle, by actor: they wear down on the story map, come out of a fight when they
    // remain after it, and go into the next fight with what's left of them
    Dictionary<Guid, List<GameEngine.Models.Battle.CarriedState>> CarriedStates { get; }

    Dictionary<string, bool> Switches { get; }

    Dictionary<string, string> Variables { get; }

    // each entity's self switches, kept by map and entity so they last when the map is left and loaded again
    Dictionary<(Guid Map, Guid Entity, SelfSwitch Key), bool> SelfSwitches { get; }

    // where entities stood when their map was left, by map and entity, for pages that remember their position
    Dictionary<(Guid Map, Guid Entity), EntityPlace> EntityPlaces { get; }

    // the world's weather, set by Set Weather and kept from map to map (a map with its own weather shows that instead)
    WeatherSettings? Weather { get; set; }

    // the time of day in hours (0 to 24), null until a new game's clock starts at the System page's start hour
    double? Clock { get; set; }

    // a Set Time stopped the clock, it stays at this time until another starts it again
    bool ClockStopped { get; set; }

    // entities a page sent away from their own map, by the map they left
    HashSet<(Guid Map, Guid Entity)> DepartedEntities { get; }

    // the entities a page sent to each map, by the map they went to
    Dictionary<Guid, List<VisitingEntity>> VisitingEntities { get; }

    // a page the player started (or an autorun) is running, the player can't walk or start another
    bool IsPlayerBusy { get; set; }

    bool SelfSwitch(MapEntity entity, SelfSwitch key);

    void SetSelfSwitch(MapEntity entity, SelfSwitch key, bool value);
}
