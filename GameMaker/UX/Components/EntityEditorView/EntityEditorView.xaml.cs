using GameMaker.UX.ViewModels.Popups.EntityEditor;
using Microsoft.UI.Xaml;

namespace GameMaker.UX.Components.EntityEditorView;

/// <summary>
/// The entity editor's body, shown in the entity editor popup and on the Common Entities page. Picking another entity
/// on that page hands it a new view model, so its bindings are read again.
/// </summary>
public partial class EntityEditorView
{
    #region Registered Dependencies

    public static readonly DependencyProperty ViewModelProperty = DependencyProperty.Register(nameof(ViewModel), typeof(EntityEditorViewModel),
        typeof(EntityEditorView), new PropertyMetadata(null, OnViewModelChanged));

    private static void OnViewModelChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is EntityEditorView view) view.Bindings.Update();
    }

    public EntityEditorViewModel? ViewModel
    {
        get => (EntityEditorViewModel?) GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    #endregion

    public EntityEditorView()
    {
        InitializeComponent();
    }
}
