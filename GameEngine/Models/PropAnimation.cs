using Windows.Foundation;
using MercuryLibrary.ImageComponents;

namespace GameEngine.Models;

/// <summary>
/// A placed animated prop (swaying sea grass). Its picture is a strip of equal frames side by side, the viewport
/// shows one frame at a time in a loop. Each placed copy starts somewhere else in the loop so a patch of them
/// doesn't move in step.
/// </summary>
public class PropAnimation(PictureBox picture, int frames, double frameWidth, double frameHeight, int frameTime, double startTime)
{
    #region Fields

    private double _elapsed = startTime;
    private int _frame = -1;

    #endregion

    #region Methods

    // milliseconds is how long one game update lasts
    public void Update(double milliseconds)
    {
        _elapsed = (_elapsed + milliseconds) % ((double) frames * frameTime);
        Show((int) (_elapsed / frameTime) % frames);
    }

    // the frame the prop starts on, before the first update
    public void Start()
    {
        Show((int) (_elapsed / frameTime) % frames);
    }

    #endregion

    #region Private Methods

    private void Show(int frame)
    {
        if (frame == _frame) return;
        _frame = frame;
        picture.Viewport = new Rect(frame * frameWidth, 0, frameWidth, frameHeight);
    }

    #endregion
}
