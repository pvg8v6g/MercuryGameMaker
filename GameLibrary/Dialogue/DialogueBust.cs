using GameLibrary.Enumerations;
using GameLibrary.Models.Fighter;

namespace GameLibrary.Dialogue;

/// <summary>
/// The picture standing on the window for a line: a large transparent portrait shown whole (Path), or a cell of a
/// face sheet in Graphics\Faces (Sheet and Index).
/// </summary>
public sealed record DialogueBust(string? Path, string? Sheet, int? Index)
{
    /// <summary>
    /// The actor's large face for the line's expression (by name, or by number counting from 1), their battle face
    /// when they have no list or the expression isn't on it, and for anyone else the page's own face. None for a
    /// line with (no face).
    /// </summary>
    public static DialogueBust? For(DialogueSpeaker speaker, Fighter? actor, string? gameDirectory, string? pageFace, int? pageFaceIndex)
    {
        if (speaker.NoFace) return null;

        if (actor is null) return pageFace is { Length: > 0 } ? new DialogueBust(null, pageFace, pageFaceIndex) : null;

        var faces = actor.FaceExpressions;
        var index = speaker.ExpressionNumber is { } number
            ? number - 1
            : speaker.Expression is { } expression
                ? faces.ToList().FindIndex(x => string.Equals(x.Name, expression, StringComparison.OrdinalIgnoreCase))
                : 0;

        if (index >= 0 && index < faces.Count && faces[index].Image is { Length: > 0 } image && gameDirectory is not null)
        {
            return new DialogueBust(System.IO.Path.Combine(gameDirectory, image), null, null);
        }

        return actor.FaceName is { Length: > 0 } sheet ? new DialogueBust(null, sheet, actor.FaceIndex) : null;
    }
}

/// <summary>
/// Which side each speaker's bust stands on through a block. A line's own side wins, then the block's setting;
/// Alternate swaps sides each time the speaker changes, starting on the left.
/// </summary>
public class DialogueSides
{
    private string? _last;
    private bool _lastOnRight;

    public void Reset()
    {
        _last = null;
        _lastOnRight = false;
    }

    /// <summary>True when this line's bust goes on the right. The key tells speakers apart (the actor's Guid or the name).</summary>
    public bool Next(DialogueSpeaker speaker, string key, DialogueFaceSide blockSide)
    {
        bool onRight;
        if (speaker.Side is { } side) onRight = side == DialogueFaceSide.Right;
        else if (blockSide == DialogueFaceSide.Right) onRight = true;
        else if (blockSide == DialogueFaceSide.Alternate) onRight = _last is not null && (key == _last ? _lastOnRight : !_lastOnRight);
        else onRight = false;

        _last = key;
        _lastOnRight = onRight;
        return onRight;
    }
}
