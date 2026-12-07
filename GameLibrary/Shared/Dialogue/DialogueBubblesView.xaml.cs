using GameLibrary.Dialogue;
using Microsoft.UI.Xaml;

namespace GameLibrary.Shared.Dialogue;

public partial class DialogueBubblesView
{
    public static readonly DependencyProperty BubblesProperty = DependencyProperty.Register(
        nameof(Bubbles), typeof(DialogueBubblesModel), typeof(DialogueBubblesView), new PropertyMetadata(null, OnBubblesChanged));

    public DialogueBubblesModel? Bubbles
    {
        get => (DialogueBubblesModel?) GetValue(BubblesProperty);
        set => SetValue(BubblesProperty, value);
    }

    public DialogueBubblesView()
    {
        InitializeComponent();
    }

    private static void OnBubblesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is DialogueBubblesView view) view.Bindings.Update();
    }
}
