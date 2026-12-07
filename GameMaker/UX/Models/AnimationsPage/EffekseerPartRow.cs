using GameLibrary.Models.Animations;
using MercuryLibrary.ImageComponents;

namespace GameMaker.UX.Models.AnimationsPage;

/// <summary>
/// One part of an animation's Effekseer effect in the Effekseer flyout, ticked while it's drawn. Unticking it adds it
/// to the layer's hidden parts, so one flash or burst far bigger than the rest of the effect can be left out. On The
/// Ground puts it in the layer's ground parts, drawn under the characters (a magic circle under the feet).
/// </summary>
public class EffekseerPartRow(EffekseerPart part, AnimationEffekseer layer)
{
    #region Properties

    // numbered from 1 for people, the layer keeps the effect's own numbers from 0
    public string Name => $"{part.Index + 1}. {part.Kind}";

    // its texture's file name, and how big it gets and how many there are, so the big one stands out
    public string Details
    {
        get
        {
            var texture = string.IsNullOrEmpty(part.Texture) ? "no texture" : Path.GetFileNameWithoutExtension(part.Texture);
            var size = part.Size > 0 ? $", size {part.Size:0.##}" : string.Empty;
            var count = part.Count > 1 ? $" x {part.Count}" : string.Empty;
            var screen = part.IsScreenPart ? " (screen dim or flash)" : string.Empty;
            return $"{texture}{size}{count}{screen}";
        }
    }

    // the list is put back in order each time, so the saved file stays tidy
    public bool IsShown
    {
        get => !layer.HiddenParts.Contains(part.Index);
        set
        {
            if (value == IsShown) return;

            layer.HiddenParts = value
                ? layer.HiddenParts.Where(x => x != part.Index).ToList()
                : layer.HiddenParts.Append(part.Index).Order().ToList();
        }
    }

    public bool IsOnGround
    {
        get => layer.GroundParts.Contains(part.Index);
        set
        {
            if (value == IsOnGround) return;

            layer.GroundParts = value
                ? layer.GroundParts.Append(part.Index).Order().ToList()
                : layer.GroundParts.Where(x => x != part.Index).ToList();
        }
    }

    #endregion
}
