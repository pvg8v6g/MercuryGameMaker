using MercuryLibrary.ImageComponents;

namespace GameEngine.Scenes;

/// <summary>
/// Makes the map's flickering light layers (the Light layer: hearths, torches, candles) waver like firelight. The
/// brightness drifts slowly, wobbles a little faster on top of that, and now and then dips, the way a flame does.
/// Steady light (the Still layer) isn't touched. Runs once per update on the game loop. Day and night can dim a layer
/// further (one that shows only at night), the level it hands in multiplies the flicker.
/// </summary>
public class LightFlicker
{
    #region Constants

    // how far the light dims at its lowest, as a share of the layer's own opacity (0.25 = down to 75%)
    private const double Depth = 0.25;

    #endregion

    #region Fields

    private readonly Random _random = new();
    private (PictureBox Picture, float Opacity)[] _layers = [];
    private int _tick;
    private double _drift = 1.0;
    private double _driftTarget = 1.0;
    private double _dip;

    #endregion

    #region Methods

    // the pictures that flicker on the map just loaded, each with the opacity it was loaded at
    public void Set(IEnumerable<PictureBox> pictures)
    {
        _layers = [.. pictures.Select(x => (x, x.Opacity))];
    }

    public void Update(Func<PictureBox, float> dayNight)
    {
        if (_layers.Length == 0) return;

        _tick++;

        // a slow drift toward a new brightness every few tenths of a second
        if (_tick % 9 == 0) _driftTarget = 1.0 - (_random.NextDouble() * 0.6);
        _drift += (_driftTarget - _drift) * 0.15;

        // a quicker wobble, and an occasional sharp dip that recovers
        var wobble = 0.5 + (0.25 * Math.Sin(_tick * 0.37)) + (0.25 * Math.Sin((_tick * 0.83) + 1.3));
        if (_random.NextDouble() < 0.02) _dip = 0.6 + (_random.NextDouble() * 0.4);
        _dip *= 0.8;

        var level = Math.Clamp((0.55 * _drift) + (0.45 * wobble) - (0.5 * _dip), 0.0, 1.0);
        var factor = (float) (1.0 - (Depth * (1.0 - level)));
        foreach (var (picture, opacity) in _layers) picture.Opacity = opacity * factor * dayNight(picture);
    }

    #endregion
}
