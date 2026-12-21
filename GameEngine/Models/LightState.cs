namespace GameEngine.Models;

/// <summary>
/// What Set Light left a map's named lights as: lit or not, and their colour when it was changed (none keeps the
/// colour the editor gave them). Saved with the game.
/// </summary>
public class LightState
{
    public bool IsOn { get; set; } = true;

    public string? Color { get; set; }
}
