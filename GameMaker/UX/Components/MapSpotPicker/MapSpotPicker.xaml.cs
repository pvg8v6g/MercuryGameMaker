using GameMaker.UX.Models.MapSpot;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;

namespace GameMaker.UX.Components.MapSpotPicker;

/// <summary>
/// A map preview to pick a spot on: the pointer moves the ghost, a click puts the spot there. The snapping lives in
/// the preview model, this only hands it the pointer in map pixels.
/// </summary>
public partial class MapSpotPicker
{
    #region Registered Dependencies

    public static readonly DependencyProperty PreviewProperty = DependencyProperty.Register(nameof(Preview), typeof(MapSpotPreview),
        typeof(MapSpotPicker), new PropertyMetadata(null, OnPreviewChanged));

    private static void OnPreviewChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is MapSpotPicker picker) picker.Bindings.Update();
    }

    public MapSpotPreview? Preview
    {
        get => (MapSpotPreview?) GetValue(PreviewProperty);
        set => SetValue(PreviewProperty, value);
    }

    #endregion

    public MapSpotPicker()
    {
        InitializeComponent();
    }

    #region Event Handlers

    private void OnPointerMoved(object sender, PointerRoutedEventArgs e) => Preview?.Hover(e.GetCurrentPoint(MapGrid).Position);

    private void OnPointerExited(object sender, PointerRoutedEventArgs e) => Preview?.Leave();

    private void OnTapped(object sender, TappedRoutedEventArgs e) => Preview?.Pick(e.GetPosition(MapGrid));

    #endregion
}
