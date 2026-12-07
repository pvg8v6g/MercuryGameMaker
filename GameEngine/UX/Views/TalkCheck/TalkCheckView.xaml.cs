using Microsoft.UI.Xaml;

namespace GameEngine.UX.Views.TalkCheck;

public partial class TalkCheckView
{
    public static readonly DependencyProperty CheckProperty = DependencyProperty.Register(
        nameof(Check), typeof(Interface.TalkCheck), typeof(TalkCheckView), new PropertyMetadata(null, OnCheckChanged));

    public Interface.TalkCheck? Check
    {
        get => (Interface.TalkCheck?) GetValue(CheckProperty);
        set => SetValue(CheckProperty, value);
    }

    public TalkCheckView()
    {
        InitializeComponent();
    }

    private static void OnCheckChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TalkCheckView view) view.Bindings.Update();
    }
}
