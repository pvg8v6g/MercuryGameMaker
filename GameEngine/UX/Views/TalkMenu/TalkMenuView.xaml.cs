using Microsoft.UI.Xaml;

namespace GameEngine.UX.Views.TalkMenu;

public partial class TalkMenuView
{
    public static readonly DependencyProperty MenuProperty = DependencyProperty.Register(
        nameof(Menu), typeof(Interface.TalkMenu), typeof(TalkMenuView), new PropertyMetadata(null, OnMenuChanged));

    public Interface.TalkMenu? Menu
    {
        get => (Interface.TalkMenu?) GetValue(MenuProperty);
        set => SetValue(MenuProperty, value);
    }

    public TalkMenuView()
    {
        InitializeComponent();
    }

    private static void OnMenuChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TalkMenuView view) view.Bindings.Update();
    }
}
