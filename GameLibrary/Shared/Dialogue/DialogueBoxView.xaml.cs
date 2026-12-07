using GameLibrary.Dialogue;
using Microsoft.UI.Xaml;

namespace GameLibrary.Shared.Dialogue;

public partial class DialogueBoxView
{
    public static readonly DependencyProperty BoxProperty = DependencyProperty.Register(
        nameof(Box), typeof(DialogueBoxModel), typeof(DialogueBoxView), new PropertyMetadata(null, OnBoxChanged));

    public DialogueBoxModel? Box
    {
        get => (DialogueBoxModel?) GetValue(BoxProperty);
        set => SetValue(BoxProperty, value);
    }

    public DialogueBoxView()
    {
        InitializeComponent();
    }

    private static void OnBoxChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is DialogueBoxView view) view.Bindings.Update();
    }
}
