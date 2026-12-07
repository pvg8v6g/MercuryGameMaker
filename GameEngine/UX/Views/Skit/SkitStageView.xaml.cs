using GameEngine.Interface;
using Microsoft.UI.Xaml;

namespace GameEngine.UX.Views.Skit;

public partial class SkitStageView
{
    public static readonly DependencyProperty StageProperty = DependencyProperty.Register(
        nameof(Stage), typeof(SkitStage), typeof(SkitStageView), new PropertyMetadata(null, OnStageChanged));

    public SkitStage? Stage
    {
        get => (SkitStage?) GetValue(StageProperty);
        set => SetValue(StageProperty, value);
    }

    public SkitStageView()
    {
        InitializeComponent();
    }

    private static void OnStageChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is SkitStageView view) view.Bindings.Update();
    }
}
