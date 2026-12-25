using System.Collections.ObjectModel;
using System.Text.Json.Serialization;
using GameLibrary.Enumerations;
using GameLibrary.Models.Locations;
using GameLibrary.Models.Media;
using GameLibrary.Utilities;

namespace GameLibrary.Models.Areas;

/// <summary>
/// A rectangle on a map, or a shape when it has corner points. OffsetX/OffsetY are the pixel position on the map, and
/// Width/Height the box round the shape.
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

    // whether nobody can walk where the water is deeper than WalkDepth (levels), at whatever level it is right now. Off,
    // water never stops anyone. Shared by a body of water like its level
    public bool StopsWalking
    {
        get;
        set => SetField(ref field, value);
    }

    public double WalkDepth
    {
        get;
        set => SetField(ref field, value);
    } = 0.35;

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

    // how far up the river above the lip the water is drawn running into the falls, pixels
    public double FallApproach
    {
        get;
        set => SetField(ref field, value);
    } = 14;

    // the mist's look (the defaults are the approved look for a falls about 200 pixels wide and tall): brightness 0 (a grey
    // haze) to 1 (white spray), how many puffs and how big, how high they rise, a puff's life in seconds (shorter is
    // faster), wind drift over a puff's life, where it rises from (pixels below the foot; negative is up the falls) and how
    // wide (times the falls' width)
    public double MistBrightness
    {
        get;
        set => SetField(ref field, value);
    } = 1;

    public int MistPuffs
    {
        get;
        set => SetField(ref field, value);
    } = 114;

    public double MistPuffSize
    {
        get;
        set => SetField(ref field, value);
    } = 148;

    public double MistRise
    {
        get;
        set => SetField(ref field, value);
    } = 75;

    public double MistLife
    {
        get;
        set => SetField(ref field, value);
    } = 8;

    public double MistDrift
    {
        get;
        set => SetField(ref field, value);
    }

    public double MistHeight
    {
        get;
        set => SetField(ref field, value);
    } = 20;

    public double MistSpread
    {
        get;
        set => SetField(ref field, value);
    } = 1.1;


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

    // a shaped area's corners in order round its edge, in pixels from the area's top left (OffsetX, OffsetY). Fewer than
    // three: the area is its rectangle. Width and Height are kept as the box round the corners
    public List<AreaPoint> Points
    {
        get;
        set => SetField(ref field, value ?? []);
    } = [];

    [JsonIgnore]
    public bool IsShaped => Points.Count >= 3;

    #endregion

    #region Methods

    // the area's edge in map pixels, corner by corner: its points, or its rectangle's four corners
    public (double X, double Y)[] Outline()
    {
        return IsShaped
            ? [.. Points.Select(p => ((double) OffsetX + p.X, (double) OffsetY + p.Y))]
            : [(OffsetX, OffsetY), (OffsetX + Width, OffsetY), (OffsetX + Width, OffsetY + Height), (OffsetX, OffsetY + Height)];
    }

    // whether a point (map pixels) is inside the area
    public virtual bool Contains(double x, double y)
    {
        if (x < OffsetX || x >= OffsetX + Width || y < OffsetY || y >= OffsetY + Height) return false;
        return !IsShaped || AreaShape.Inside(Outline(), x, y);
    }

    // whether a box overlaps the area, both in map pixels times the scale (the game's scaled pixels). Boxes that only touch
    // its edge don't overlap it
    public virtual bool Overlaps(double x, double y, double width, double height, double scale = 1)
    {
        var left = OffsetX * scale;
        var top = OffsetY * scale;
        if (!(x < left + Width * scale && left < x + width && y < top + Height * scale && top < y + height)) return false;
        return !IsShaped || AreaShape.Overlaps([.. Outline().Select(p => (p.X * scale, p.Y * scale))], x, y, width, height);
    }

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
