using System.Collections.ObjectModel;
using System.Text.Json.Serialization;
using GameLibrary.Enumerations;
using GameLibrary.Models.Areas;
using GameLibrary.Models.Locations;
using GameLibrary.Models.Media;
using GameLibrary.Models.Weathers;

namespace GameLibrary.Models.GameMaps;

public partial class GameMap : BaseModel
{
    #region Properties

    // the java editor stored the map size in pixels at this tile size
    private const int LegacyTileSize = 48;

    /// <summary>
    /// The width of the map in tiles (a 21 tile map at 48px is 1008px wide).
    /// </summary>
    [JsonPropertyName("TileWidth")]
    public int Width
    {
        get;
        set => SetField(ref field, Math.Max(1, value));
    } = 21;

    /// <summary>
    /// The height of the map in tiles (a 21 tile map at 48px is 1008px tall).
    /// </summary>
    [JsonPropertyName("TileHeight")]
    public int Height
    {
        get;
        set => SetField(ref field, Math.Max(1, value));
    } = 21;

    // reads the pixel sizes saved by the java editor, never written
    [JsonInclude, JsonPropertyName("Width")]
    private int PixelWidth
    {
        set => Width = value / LegacyTileSize;
    }

    [JsonInclude, JsonPropertyName("Height")]
    private int PixelHeight
    {
        set => Height = value / LegacyTileSize;
    }

    // can we run
    public bool DisableDash
    {
        get;
        set => SetField(ref field, value);
    }

    // do we do battle on this map
    public bool BattleMap
    {
        get;
        set => SetField(ref field, value);
    }

    // indoors: the world's rain and snow don't show (their sound carries on, muffled), ash still drifts in
    public bool Interior
    {
        get;
        set => SetField(ref field, value);
    }

    // whether the time of day tints the map, Auto tints it unless it is an interior
    public MapDayTint DayTint
    {
        get;
        set => SetField(ref field, value);
    }

    // how dark the map is at any hour (a cave, a shuttered room), 0 to 1: its lights matter all day. 0 leaves it to the clock
    public double Darkness
    {
        get;
        set => SetField(ref field, Math.Clamp(value, 0, 1));
    }

    // the colour the darkness tends to, a deep blue by default
    public string DarknessColor
    {
        get;
        set => SetField(ref field, value);
    } = DefaultDarknessColor;

    public const string DefaultDarknessColor = "#141A2A";

    // the map's own weather (ash over a volcano), it shows here whatever the world's weather is. None uses the world's
    public WeatherSettings? Weather
    {
        get;
        set => SetField(ref field, value);
    }

    // walking off the absolute edge of the map teleports you to the connected map
    public Guid? North
    {
        get;
        set => SetField(ref field, value);
    }

    public Guid? East
    {
        get;
        set => SetField(ref field, value);
    }

    public Guid? South
    {
        get;
        set => SetField(ref field, value);
    }

    public Guid? West
    {
        get;
        set => SetField(ref field, value);
    }

    // where the player appears when this map is tested from the editor, a real game starts at the game start instead
    public SpawnPoint? TestSpawn
    {
        get;
        set => SetField(ref field, value);
    }

    // location tags (DialogueSystem.md 3.4), such as camp or no_talk: conversations can be kept to places by them
    public ObservableCollection<string> Tags { get; init; } = [];

    // the editor's one line of tags
    [JsonIgnore]
    public string TagsText
    {
        get => LocationTags.Join(Tags);
        set
        {
            LocationTags.Set(Tags, value);
            OnPropertyChanged();
        }
    }

    // tree folder structure (this is for the game editor only to place maps in a tree structure)
    public Guid? ParentGuid
    {
        get;
        set => SetField(ref field, value);
    }

    // this isn't a real map but a parent only (good for things like "dungeon 1" and then dungeon 1 maps are inside)
    public bool FolderOnly
    {
        get;
        init => SetField(ref field, value);
    }

    // editor only remembers if the map tree node was left open
    public bool IsExpanded
    {
        get;
        set => SetField(ref field, value);
    }

    // map id finds the map images in the game engine; these only change a layer's default z, opacity or blend when a map needs to
    public ObservableCollection<MapLayer> LayerOptions { get; init; } = [];

    // the environments (water, lava, fog) drawn on this map and how each one is drawn
    public ObservableCollection<MapEnvironment> Environments { get; init; } = [];

    public AudioFile? Bgm
    {
        get;
        set => SetField(ref field, value);
    }

    public AudioFile? Bgs
    {
        get;
        set => SetField(ref field, value);
    }

    // the entities on this map
    public ObservableCollection<Entity> Entities { get; init; } = [];

    // any areas on this map
    public ObservableCollection<MapArea> Areas { get; init; } = [];

    // the trees, rocks and the like placed on this map, each one points at a prop in the catalogue
    public ObservableCollection<MapProp> Props { get; init; } = [];

    // lights placed on the map, drawn from code
    public ObservableCollection<MapLight> Lights { get; init; } = [];

    // the high ground, low ground and cliffs painted with the Terrain tool, null when none ever were
    public MapTerrain? Terrain { get; set; }

    // the lines patrolling entities walk, drawn with the paths tool
    public ObservableCollection<PatrolPath> PatrolPaths { get; init; } = [];

    #endregion
}
