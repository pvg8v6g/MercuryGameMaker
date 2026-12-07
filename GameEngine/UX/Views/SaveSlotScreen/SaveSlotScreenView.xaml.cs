using Microsoft.UI.Xaml;

namespace GameEngine.UX.Views.SaveSlotScreen;

public partial class SaveSlotScreenView
{
    public static readonly DependencyProperty ScreenProperty = DependencyProperty.Register(
        nameof(Screen), typeof(Interface.SaveSlotScreen), typeof(SaveSlotScreenView), new PropertyMetadata(null, OnScreenChanged));

    public Interface.SaveSlotScreen? Screen
    {
        get => (Interface.SaveSlotScreen?) GetValue(ScreenProperty);
        set => SetValue(ScreenProperty, value);
    }

    public SaveSlotScreenView()
    {
        InitializeComponent();
    }

    private static void OnScreenChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is SaveSlotScreenView view) view.Bindings.Update();
    }
}
