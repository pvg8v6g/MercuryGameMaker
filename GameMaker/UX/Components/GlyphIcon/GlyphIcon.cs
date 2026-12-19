using GameMaker.UX.Resources;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;

namespace GameMaker.UX.Components.GlyphIcon;

/// <summary>
/// An icon from a glyph code, used where a FontIcon would be. The editor's own icons (EngineIcons) are drawn from
/// their shapes, every other code from the Segoe Fluent Icons font, so a glyph string can name either. FontSize is the
/// icon's size and Foreground its colour, as on a FontIcon.
/// </summary>
public partial class GlyphIcon : ContentControl
{
    public static readonly DependencyProperty GlyphProperty = DependencyProperty.Register(
        nameof(Glyph), typeof(string), typeof(GlyphIcon), new PropertyMetadata(string.Empty, OnGlyphChanged));

    public GlyphIcon()
    {
        DefaultStyleKey = typeof(ContentControl);
        IsTabStop = false;
        // a FontIcon's own default size
        FontSize = 20;
        HorizontalContentAlignment = HorizontalAlignment.Center;
        VerticalContentAlignment = VerticalAlignment.Center;
        RegisterPropertyChangedCallback(FontSizeProperty, (_, _) => UpdateIcon());
        UpdateIcon();
    }

    // the icon's code, e.g. "&#xE4F5;" in XAML or an EngineIcons constant
    public string Glyph
    {
        get => (string) GetValue(GlyphProperty);
        set => SetValue(GlyphProperty, value);
    }

    private static void OnGlyphChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is GlyphIcon icon) icon.UpdateIcon();
    }

    private void UpdateIcon()
    {
        if (EngineIcons.Geometry(Glyph, FontSize) is { } shape)
        {
            var path = new PathIcon { Data = shape, Width = FontSize, Height = FontSize };
            // the shape takes this control's colour, like a FontIcon's glyph does
            path.SetBinding(IconElement.ForegroundProperty, new Binding { Source = this, Path = new PropertyPath(nameof(Foreground)) });
            Content = path;
            return;
        }

        Content = new FontIcon { Glyph = Glyph ?? string.Empty, FontSize = FontSize };
    }
}
