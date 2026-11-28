using GameLibrary.Models;
using GameLibrary.Utilities;
using Microsoft.UI.Xaml;
using GameLibrary.Services.Graphics;
using GameLibrary.Utilities.ComponentModels;
using GameMaker.AppMain;
using Microsoft.Extensions.DependencyInjection;

namespace GameMaker.UX.Components.EngineIcon;

public sealed partial class EngineIcon
{
    public static readonly DependencyProperty IconProperty = DependencyProperty.Register(
        nameof(Icon), typeof(GameIcon), typeof(EngineIcon), new PropertyMetadata(GameIcon.None, OnIconChanged));

    private static void OnIconChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is EngineIcon engineIcon) engineIcon.UpdateCroppedImage().Forget();
    }

    // the icon and the sheet it's on
    public GameIcon Icon
    {
        get => (GameIcon) GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public CroppedImage CroppedImage { get; } = new();

    private static IGraphicsService GraphicsService => App.Services!.GetRequiredService<IGraphicsService>();

    // the icon the picture was last made for, so loading the control (a row scrolled back into view, a page shown
    // again) doesn't look it up a second time
    private GameIcon? _shownIcon;

    public EngineIcon()
    {
        InitializeComponent();
        Loaded += (_, _) => UpdateCroppedImage().Forget();
    }

    private async Task UpdateCroppedImage()
    {
        var icon = Icon ?? GameIcon.None;
        if (icon == _shownIcon) return;
        _shownIcon = icon;

        // cell 0 of every sheet is empty, so no icon needs no sheet at all
        if (icon.IsNone)
        {
            CroppedImage.ImageSource = null;
            CroppedImage.Rect = null;
            return;
        }

        var image = await GraphicsService.GetIcon(icon);

        // the icon changed again while this one was loading
        if (icon != _shownIcon) return;
        CroppedImage.ImageSource = image.ImageSource;
        CroppedImage.Rect = image.Rect;
    }
}
