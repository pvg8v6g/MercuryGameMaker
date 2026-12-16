using System.Collections.ObjectModel;
using System.Numerics;
using Windows.Foundation;
using GameLibrary.Enumerations;
using GameLibrary.Models.Props;
using GameLibrary.Utilities;
using MercuryLibrary.ImageComponents;
using Microsoft.UI.Xaml;

namespace GameMaker.UX.ViewModels.PropsPage;

/// <summary>
/// The Props page's water preview: the prop on grass, drawn by the game's own canvas so it looks the way the game draws
/// it. Holding water it shows its water at the fill set; standing in or floating on water it stands in a small pool with
/// the part under the surface tinted by the water, and a floating one bobs and sways with the pool's current.
/// </summary>
public sealed class PropWaterPreview : IDisposable
{
    #region Constants

    public const double Width = 280;
    public const double Height = 180;

    // the pool's floor, its level and how fast it runs (map pixels a second), so a floating prop sways
    private const float PoolFloor = -1.2f;
    private const float PoolLevel = -0.15f;
    private static readonly Vector2 PoolFlow = new(30, 0);

    #endregion

    #region Fields

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly DateTime _start = DateTime.Now;
    private PictureBox? _above;
    private PictureBox? _under;
    private Water? _pool;
    private Prop? _prop;
    private double _scale = 1;
    private double _baseX;
    private double _baseY;
    private double _width;
    private double _height;

    #endregion

    #region Properties

    public ObservableCollection<PictureBox> Sprites { get; } = [];

    #endregion

    public PropWaterPreview()
    {
        _timer.Tick += (_, _) => Animate();
    }

    #region Methods

    // shows the prop (its drawn picture, one frame of it) and its water. grassPath is the backdrop, none is plain
    public void Show(Prop? prop, string? picturePath, double width, double height, string? heldWaterPath, PropWaterData? held, string? grassPath)
    {
        _timer.Stop();
        Sprites.Clear();
        _above = _under = null;
        _pool = null;
        _prop = prop;
        if (prop is null || picturePath is null || width <= 0 || height <= 0) return;

        // as big as fits, in whole steps so the pixels stay square
        _scale = Math.Clamp(Math.Floor(Math.Min(Width * 0.6 / width, Height * 0.6 / height)), 1, 4);
        _width = width;
        _height = height;
        var mapWidth = Width / _scale;
        var mapHeight = Height / _scale;
        _baseX = mapWidth / 2;
        _baseY = mapHeight * 0.86;
        var scale = (float) _scale;

        // the canvas scales a picture about its middle, so a scaled one sits further in by half of what it grew
        if (grassPath is not null)
        {
            Sprites.Add(new PictureBox
            {
                ImagePath = grassPath, Viewport = new Rect(0, 0, Math.Ceiling(mapWidth), Math.Ceiling(mapHeight)), ScaleX = scale, ScaleY = scale,
                X = Grown(Math.Ceiling(mapWidth)), Y = Grown(Math.Ceiling(mapHeight))
            });
        }

        var inWater = prop.Water is PropWater.StandsInWater or PropWater.Floats;
        if (inWater)
        {
            _under = Picture(picturePath, WaterlineSide.Below);
            Sprites.Add(_under);
            _pool = new Water
            {
                Width = (float) mapWidth,
                Height = (float) mapHeight,
                ScaleX = scale,
                ScaleY = scale,
                Level = PoolLevel,
                Style = WaterStyle.ClearRiver,
                Regions = [new WaterRegion(new Rect(0, mapHeight * 0.32, mapWidth, mapHeight * 0.68), PoolFloor, 0, PoolFlow, 14)]
            };
            _pool.DryOut();
            Sprites.Add(_pool);
        }

        _above = Picture(picturePath, WaterlineSide.Above);
        if (prop.Water == PropWater.HoldsWater && heldWaterPath is not null && held is not null)
        {
            _above.HeldWaterPath = heldWaterPath;
            _above.HeldWaterLevel = held.LevelFor(prop.WaterFill);
            _above.HeldWaterStyle = WaterBuilder.Style(prop.WaterStyle);
        }

        Sprites.Add(_above);
        Animate();
        if (inWater) _timer.Start();
    }

    public void Dispose() => _timer.Stop();

    #endregion

    #region Private Methods

    // how far in a picture this many pixels across has to go so its scaled copy starts where it should
    private int Grown(double size) => (int) Math.Round(size * (_scale - 1) / 2);

    private PictureBox Picture(string path, WaterlineSide side) => new()
    {
        ImagePath = path,
        Viewport = new Rect(0, 0, _width, _height),
        ScaleX = (float) _scale,
        ScaleY = (float) _scale,
        WaterlineSide = side
    };

    // places the prop, cut where the pool's surface meets it, and moves a floating one
    private void Animate()
    {
        if (_above is null || _prop is null) return;

        var offset = Vector2.Zero;
        float? line = null;
        if (_pool is not null)
        {
            var floats = _prop.Water == PropWater.Floats;
            var depth = _pool.DepthAt((float) _baseX, (float) _baseY - 1);
            if (floats && PropWaterMotion.IsAfloat(depth, _prop.WaterDraft))
            {
                offset = PropWaterMotion.FloatOffset((DateTime.Now - _start).TotalSeconds, _pool.FlowAt((float) _baseX, (float) _baseY - 1), 0);
            }

            line = PropWaterMotion.Waterline((float) _height, depth, floats, _prop.WaterDraft);
        }

        var cutWidth = PropWaterMotion.CutWidth((float) _width);
        foreach (var picture in new[] { _above, _under }.OfType<PictureBox>())
        {
            picture.X = (int) Math.Round(((_baseX - (_width / 2) + offset.X) * _scale) + Grown(_width));
            picture.Y = (int) Math.Round(((_baseY - _height + offset.Y) * _scale) + Grown(_height));
            picture.Waterline = line;
            picture.WaterlineWidth = cutWidth;
            picture.WaterlineCurve = cutWidth * Water.ContactSquash / 4;
        }
    }

    #endregion
}
