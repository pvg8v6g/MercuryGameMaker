using GameLibrary.Dialogue;
using Microsoft.UI.Xaml;

namespace GameLibrary.Shared.Dialogue;

public partial class DialogueBacklogView
{
    public static readonly DependencyProperty BacklogProperty = DependencyProperty.Register(
        nameof(Backlog), typeof(DialogueBacklogModel), typeof(DialogueBacklogView), new PropertyMetadata(null, OnBacklogChanged));

    public DialogueBacklogModel? Backlog
    {
        get => (DialogueBacklogModel?) GetValue(BacklogProperty);
        set => SetValue(BacklogProperty, value);
    }

    public DialogueBacklogView()
    {
        InitializeComponent();
    }

    private static void OnBacklogChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is DialogueBacklogView view) view.Bindings.Update();
    }
}
