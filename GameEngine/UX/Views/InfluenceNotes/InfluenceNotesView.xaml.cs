using Microsoft.UI.Xaml;

namespace GameEngine.UX.Views.InfluenceNotes;

public partial class InfluenceNotesView
{
    public static readonly DependencyProperty NotesProperty = DependencyProperty.Register(
        nameof(Notes), typeof(Interface.InfluenceNotes), typeof(InfluenceNotesView), new PropertyMetadata(null, OnNotesChanged));

    public Interface.InfluenceNotes? Notes
    {
        get => (Interface.InfluenceNotes?) GetValue(NotesProperty);
        set => SetValue(NotesProperty, value);
    }

    public InfluenceNotesView()
    {
        InitializeComponent();
    }

    private static void OnNotesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is InfluenceNotesView view) view.Bindings.Update();
    }
}
