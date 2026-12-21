using GameLibrary.Enumerations;
using GameLibrary.Models;
using GameLibrary.Models.Fighter;
using GameLibrary.Models.Weathers;

namespace GameEngine.Models.Save;

/// <summary>
/// One save slot: everything about a game in progress, so loading it carries on exactly where the player saved.
/// Things from the game data are kept by their Guid; only what the game changed is kept in full (the actors as they
/// are now, the entities pages sent to other maps). Written as one JSON file per slot by the SaveService.
/// </summary>
public class SaveFile
{
    // bumped when the layout changes, so an older save can be read and brought up to date
    public const int CurrentVersion = 1;

    public int Version { get; set; } = CurrentVersion;

    #region Shown in the slot list

    public DateTime SavedAt { get; set; }

    public TimeSpan PlayTime { get; set; }

    public string LeaderName { get; set; } = string.Empty;

    public int LeaderLevel { get; set; }

    public string MapName { get; set; } = string.Empty;

    #endregion

    #region Where the player is

    public Guid MapGuid { get; set; }

    // the player sprite's top left in unscaled map pixels, and the way it faces
    public double PlayerX { get; set; }

    public double PlayerY { get; set; }

    public Direction PlayerDirection { get; set; } = Direction.Down;

    #endregion

    #region The party

    public List<Guid> ActiveParty { get; set; } = [];

    public List<Guid> OwnedParty { get; set; } = [];

    // each actor as it is in this game: level, life, equipment, artes, names changed by pages
    public List<Fighter> Actors { get; set; } = [];

    public List<SavedCarriedState> CarriedStates { get; set; } = [];

    public Dictionary<Guid, int> Items { get; set; } = [];

    public int Money { get; set; }

    #endregion

    #region The world

    public Dictionary<string, bool> Switches { get; set; } = [];

    public Dictionary<string, string> Variables { get; set; } = [];

    public List<SavedSelfSwitch> SelfSwitches { get; set; } = [];

    // where entities that remember their position were left, on every map (the current one included)
    public List<SavedPlace> EntityPlaces { get; set; } = [];

    public List<SavedEntityKey> DepartedEntities { get; set; } = [];

    public List<SavedVisitor> VisitingEntities { get; set; } = [];

    public WeatherSettings? Weather { get; set; }

    // the time of day in hours, and whether a Set Time stopped the clock
    public double? Clock { get; set; }

    public bool ClockStopped { get; set; }

    public List<Guid> InspectedEnemies { get; set; } = [];

    // the dialogue system's seen talks, by Key, and the talk log in the order they were seen
    public List<string> SeenConversations { get; set; } = [];

    public List<string> TalkLog { get; set; } = [];

    // each actor's influence, by actor Guid
    public Dictionary<Guid, int> Influence { get; set; } = [];

    // location tags pages turned on, and the talk board's pacing (who has had their new talk, at which chapter)
    public List<string> LocationTagsAdded { get; set; } = [];

    public Dictionary<Guid, string> TalkPacing { get; set; } = [];

    // seconds left before the next skit can be offered, so loading doesn't fire a prompt straight away
    public double SkitCooldown { get; set; }

    // the water levels pages set, by "map/body"
    public Dictionary<string, double> WaterLevels { get; set; } = [];

    // how full pages left the props that hold water, by "map/prop name"
    public Dictionary<string, double> PropWaterFills { get; set; } = [];

    // what Set Light left named lights as, by "map/light name", and the leader's lantern (none: no lantern)
    public Dictionary<string, LightState> LightStates { get; set; } = [];

    public GameLibrary.Models.GameMaps.MapLight? LeaderLight { get; set; }

    #endregion
}

/// <summary>A self switch on an entity of a map.</summary>
public record SavedSelfSwitch(Guid Map, Guid Entity, SelfSwitch Key, bool Value);

/// <summary>Where an entity of a map was left.</summary>
public record SavedPlace(Guid Map, Guid Entity, double X, double Y, double Z, double SortZ, Direction Direction);

/// <summary>An entity of a map, by Guid.</summary>
public record SavedEntityKey(Guid Map, Guid Entity);

/// <summary>An entity a page sent to another map, with the map it went to.</summary>
public record SavedVisitor(Guid Map, Entity Entity, int X, int Y, Direction Direction);

/// <summary>A state on a party member outside battle: the state by Guid, and its stacks and clock.</summary>
public record SavedCarriedState(
    Guid Actor,
    Guid State,
    int Level,
    double Power,
    double Accuracy,
    double Critical,
    Guid? SourceActor,
    int Stacks,
    int Left,
    int NextTick);
