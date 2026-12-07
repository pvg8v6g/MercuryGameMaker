using Microsoft.UI.Xaml;

namespace GameEngine.UX.Views.TitleScreen;

public partial class TitleScreenView
{
    public static readonly DependencyProperty ScreenProperty = DependencyProperty.Register(
        nameof(Screen), typeof(Interface.TitleScreen), typeof(TitleScreenView), new PropertyMetadata(null, OnScreenChanged));

    public Interface.TitleScreen? Screen
    {
        get => (Interface.TitleScreen?) GetValue(ScreenProperty);
        set => SetValue(ScreenProperty, value);
    }

    public TitleScreenView()
    {
        InitializeComponent();
    }

    private static void OnScreenChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TitleScreenView view) view.Bindings.Update();
    }
}
