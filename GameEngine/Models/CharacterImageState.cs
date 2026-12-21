using GameLibrary.Utilities;

namespace GameEngine.Models;

/// <summary>
/// The character picture drawn for an entity and where its walk animation is.
/// </summary>
public class CharacterImageState
{
    #region Properties

    public SceneSprite? Sprite { get; set; }

    // the part of the character under the water while they wade, drawn before the water so it tints it
    public SceneSprite? Underwater { get; set; }

    public bool Wading { get; set; }

    // the shadows the character throws (under the feet, from the sun or moon, from lights), drawn just before them
    public SceneSprite? Shadow { get; set; }

    // on a map with heights: the height the character stands at and the pixel it came from, followed step by step, and the map and level it was
    // worked out for (a new map or a level change starts it again)
    public MapDepth.Footing? Footing { get; set; }

    public int GroundVersion { get; set; }

    public int GroundLevel { get; set; }

    // the character sheet the sprite was made from, a page change can swap it
    public string? ImagePath { get; set; }

    // the column picked in the editor, a new pick makes a new sprite
    public int Index { get; set; }

    // a walking sheet holds characters of 3 frames by 4 directions, this is the picked character's top left cell
    public bool Walks { get; set; }

    public int Column { get; set; }

    public int Row { get; set; }

    // the walk frame inside the character: 0 and 2 are steps, 1 is standing
    public int Frame { get; set; }

    public int SteppingIndex { get; set; }

    public int SteppingTimer { get; set; }

    public int NotMovingTimer { get; set; }

    // true while the walk is running, so the standing frame shown between the steps isn't mistaken for a new walk
    public bool Walking { get; set; }

    #endregion
}
