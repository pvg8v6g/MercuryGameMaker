using System.Collections.ObjectModel;
using GameEngine.Models;
using GameLibrary.Services.GameData;
using MercuryLibrary.ImageComponents;
using MercuryLibrary.WinUI3Components;
using Microsoft.UI.Dispatching;

namespace GameEngine.Scenes;

/// <summary>
/// Hands the game canvas its pictures. Sprites are placed on screen through the camera and drawn lowest z first.
/// Rendering happens on the game loop thread, the canvas' list is only swapped on the ui thread.
/// </summary>
public partial class Renderer(IGameDataService gameDataService) : PropertyChangedUpdater
{
    #region Constants

    // far off screen, where pictures that are only there to be loaded are put
    private const int Hidden = -100_000;

    #endregion

    #region Fields

    private readonly DispatcherQueue _dispatcherQueue = DispatcherQueue.GetForCurrentThread();
    private PictureBox[] _shown = [];
    private ScreenTransition? _transition;

    #endregion

    #region Properties

    // what the canvas draws, in draw order. Always a new list, never changed once the canvas has it: the canvas
    // draws on its own thread, and clearing and refilling a list it is drawing shows black frames
    public ObservableCollection<PictureBox> Nodes
    {
        get;
        private set => SetField(ref field, value);
    } = [];

    // how black the screen is, 0 shows the game and 1 is fully faded out
    public double Fade
    {
        get;
        private set => SetField(ref field, value);
    }

    // how white the screen is, a lightning flash
    public double Flash
    {
        get;
        private set => SetField(ref field, value);
    }

    #endregion

    #region Methods

    public void Render(IEnumerable<SceneSprite> sprites, GameCamera camera)
    {
        // the canvas scales a picture around its center, this keeps the scaled picture's top left on the sprite
        var grow = gameDataService.ScaleFactor - 1.0;

        // z is the layer (ground, the map, parallax, light). On the map anything underneath a higher level goes first,
        // then everything sorts by where it meets the ground, flat props before anything standing
        var ordered = sprites
            .OrderBy(x => x.Picture.Z)
            .ThenBy(x => x.Tier)
            .ThenBy(x => x.SortY)
            .ToArray();
        foreach (var sprite in ordered)
        {
            if (sprite.PlacesItself) continue;

            sprite.Picture.X = (int) Math.Round(sprite.X - camera.X + (sprite.Width * grow / 2.0));
            sprite.Picture.Y = (int) Math.Round(sprite.Y - camera.Y + (sprite.Height * grow / 2.0));
        }

        // a battle transition redraws everything under it, so it always goes last
        var pictures = ordered.Select(x => x.Picture);
        if (_transition is not null) pictures = pictures.Append(_transition);
        SetNodes([.. pictures]);
    }

    // the battle transition drawn over the whole screen, none when there isn't one. Called from the game loop
    public void SetTransition(ScreenTransition? transition) => _transition = transition;

    // called from the game loop, the screen changes on the ui thread
    public void SetFade(double fade)
    {
        _dispatcherQueue.TryEnqueue(() => Fade = Math.Clamp(fade, 0.0, 1.0));
    }

    // called from the game loop, the screen changes on the ui thread
    public void SetFlash(double flash)
    {
        _dispatcherQueue.TryEnqueue(() => Flash = Math.Clamp(flash, 0.0, 1.0));
    }

    // the canvas loads an image the first time it is handed a picture of it, handing it every image of the map at
    // once (off-screen) starts them all loading, so an animation's frames are ready before they are shown
    public void Preload(IEnumerable<string> paths)
    {
        var pictures = paths.Distinct().Select(path => new PictureBox { ImagePath = path, X = Hidden, Y = Hidden, Opacity = 0 }).ToArray();
        if (pictures.Length == 0) return;

        _shown = [];
        _dispatcherQueue.TryEnqueue(() => Nodes = [.. pictures]);
    }

    #endregion

    #region Private Methods

    // the canvas only needs a new list when a picture is added, removed or changes places
    private void SetNodes(PictureBox[] pictures)
    {
        if (pictures.SequenceEqual(_shown)) return;
        _shown = pictures;

        // a new list swapped in whole, never Remove either: the canvas disposes a removed picture's bitmap even
        // when another picture still uses it
        _dispatcherQueue.TryEnqueue(() => Nodes = [.. pictures]);
    }

    #endregion
}
