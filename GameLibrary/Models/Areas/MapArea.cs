using System.Collections.ObjectModel;
using System.Text.Json.Serialization;
using GameLibrary.Enumerations;
using GameLibrary.Models.Locations;
using GameLibrary.Models.Media;

namespace GameLibrary.Models.Areas;

/// <summary>
/// A rectangle on a map. OffsetX/OffsetY are the pixel position on the map.
/// </summary>
public partial class MapArea : Area
{
    #region Properties

    public MapAreaType AreaType
    {
        get;
        set => SetField(ref field, value);
    }

    // the color the area is drawn in (editor and test overlay), none is its type's color
    public GameColor? Color
    {
        get;
        set => SetField(ref field, value);
    }

    // the sound played when walking inside a footstep area
    public AudioFile? Footstep
    {
        get;
        set => SetField(ref field, value);
    }

    // the directions a collision area stops entities moving onto it in, all four is a solid wall
    public bool BlocksUp
    {
        get;
        set => SetField(ref field, value);
    } = true;

    public bool BlocksDown
    {
        get;
        set => SetField(ref field, value);
    } = true;

    public bool BlocksLeft
    {
        get;
        set => SetField(ref field, value);
    } = true;

    public bool BlocksRight
    {
        get;
        set => SetField(ref field, value);
    } = true;

    // a heat haze area: how far it pulls the ground (pixels), the size of one ripple and how fast it rises (pixels a second)
    public double HazeStrength
    {
        get;
        set => SetField(ref field, value);
    } = 3;

    public double HazeRippleSize
    {
        get;
        set => SetField(ref field, value);
    } = 32;

    public double HazeSpeed
    {
        get;
        set => SetField(ref field, value);
    } = 40;

    // a water area: its banks are at its level and its floor is this many levels below them
    public double WaterDepth
    {
        get;
        set => SetField(ref field, value);
    } = 1;

    // which way the water runs and how fast, in pixels a second
    public FlowDirection FlowDirection
    {
        get;
        set => SetField(ref field, value);
    }

    public double FlowSpeed
    {
        get;
        set => SetField(ref field, value);
    } = 40;

    // how wide the sloping shore is, in pixels: the floor rises from its depth up to the bank across it. Small for a
    // channel between walls, wide for a beach
    public double ShoreWidth
    {
        get;
        set => SetField(ref field, value);
    } = 32;

    // where the water's surface is, in levels like the area's own (0 is the ground, -0.15 is a little under it).
    // Water areas with the same name are one body of water and share this level, so they fill and drain together
    public double WaterLevel
    {
        get;
        set => SetField(ref field, value);
    } = -0.15;

    // how the water looks: the sea, a clear river, a dark cave pool, a murky swamp or the Dam's cold grey. Shared by a
    // body of water like its level
    public WaterStylePreset WaterStyle
    {
        get;
        set => SetField(ref field, value);
    }

    // a web of light on the floor of the shallows along the shore. Shared by a body of water like its level
    public bool ShowRipples
    {
        get;
        set => SetField(ref field, value);
    } = true;

    // rapids, 0 (none) to 1: standing waves over the rocks and churned water carried downstream. Give it a fast flow too
    public double WaterRoughness
    {
        get;
        set => SetField(ref field, value);
    }

    // a waterfall area: how much water comes over (0 to 1, a trickle of ribbons to one full sheet) and how fast it falls
    public double FallStrength
    {
        get;
        set => SetField(ref field, value);
    } = 1;

    public double FallSpeed
    {
        get;
        set => SetField(ref field, value);
    } = 150;

    // spray billowing up off the foot of the falls like smoke, and how thick it is
    public bool ShowMist
    {
        get;
        set => SetField(ref field, value);
    } = true;

    public double MistDensity
    {
        get;
        set => SetField(ref field, value);
    } = 0.1;


    // location tags (DialogueSystem.md 3.4), such as camp or no_talk: on while the player stands in the area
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

    #endregion

    #region Methods

    // the ground of the area's level: a raised platform's top or a bridge deck. Collisions and level changes only
    // say where you can walk and how you get there, heat haze and waterfalls are only seen, any other area is somewhere
    // you stand
    public bool IsSurface => AreaType is not (MapAreaType.Collision or MapAreaType.LevelChange or MapAreaType.HeatHaze or MapAreaType.Waterfall);

    // whether moving this way onto the area is stopped
    public bool Blocks(Direction direction) => direction switch
    {
        Direction.Up => BlocksUp,
        Direction.Down => BlocksDown,
        Direction.Left => BlocksLeft,
        Direction.Right => BlocksRight,
        _ => false
    };

    #endregion
}
