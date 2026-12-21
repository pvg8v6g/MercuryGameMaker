using GameLibrary.Models.GameMaps;
using GameLibrary.Utilities;
using Microsoft.UI;
using Microsoft.UI.Xaml.Media;

namespace GameMaker.UX.Models.MainPage;

/// <summary>
/// A placed light as the Lights tool draws it over the map, in map pixels: a dot in its colour on its spot on the ground,
/// a ring at its reach (drag the ring to change it), and its name. The picked light is ringed in white and its reach drawn
/// solid; the others are dashed and faint. Lights that are off are drawn hollow.
/// </summary>
public class LightMarker(MapLight light, bool picked, bool focused)
{
    private const double Size = 18;

    private static readonly Brush PickedRing = new SolidColorBrush(Colors.White);
    private static readonly Brush OtherRing = new SolidColorBrush(ColorHelper.FromArgb(200, 40, 40, 40));

    public MapLight Light => light;

    public double Left => light.X - (Size / 2);

    public double Top => light.Y - (Size / 2);

    public double Diameter => Size;

    public Brush Fill => new SolidColorBrush(light.IsOn ? light.Color.ToColorOr(Colors.White) : Colors.Transparent);

    public Brush Ring => picked ? PickedRing : OtherRing;

    public Brush ReachStroke => new SolidColorBrush(light.Color.ToColorOr(Colors.White) is var color
        ? ColorHelper.FromArgb((byte) (picked ? 230 : focused ? 140 : 70), color.R, color.G, color.B)
        : Colors.White);

    public double ReachThickness => picked ? 2 : 1;

    public DoubleCollection ReachDash => picked ? [] : [4, 3];

    public double ReachLeft => light.X - light.Radius;

    public double ReachTop => light.Y - light.Radius;

    public double ReachDiameter => light.Radius * 2;

    public string Name => light.Name ?? string.Empty;

    public bool HasName => !string.IsNullOrEmpty(light.Name);
}
