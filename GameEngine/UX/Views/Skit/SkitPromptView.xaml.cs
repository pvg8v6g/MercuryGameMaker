using GameEngine.Interface;
using Microsoft.UI.Xaml;

namespace GameEngine.UX.Views.Skit;

public partial class SkitPromptView
{
    public static readonly DependencyProperty PromptProperty = DependencyProperty.Register(
        nameof(Prompt), typeof(SkitPrompt), typeof(SkitPromptView), new PropertyMetadata(null, OnPromptChanged));

    public SkitPrompt? Prompt
    {
        get => (SkitPrompt?) GetValue(PromptProperty);
        set => SetValue(PromptProperty, value);
    }

    public SkitPromptView()
    {
        InitializeComponent();
    }

    private static void OnPromptChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is SkitPromptView view) view.Bindings.Update();
    }
}
