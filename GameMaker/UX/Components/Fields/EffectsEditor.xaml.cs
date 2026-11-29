using GameMaker.UX.ViewModels.Fields;
using Microsoft.UI.Xaml;

namespace GameMaker.UX.Components.Fields;

/// <summary>
/// A record's field groups as cards (<see cref="FieldGroups"/>), with an Add an Effect button for the effects it
/// doesn't have yet, and the templates to start from while <see cref="ShowsTemplates"/>.
/// </summary>
public sealed partial class EffectsEditor
{
    public static readonly DependencyProperty GroupsProperty = DependencyProperty.Register(
        nameof(Groups), typeof(FieldGroups), typeof(EffectsEditor), new PropertyMetadata(null));

    public FieldGroups? Groups
    {
        get => (FieldGroups?) GetValue(GroupsProperty);
        set => SetValue(GroupsProperty, value);
    }

    // the templates (TemplateItem) to start from
    public static readonly DependencyProperty TemplatesProperty = DependencyProperty.Register(
        nameof(Templates), typeof(object), typeof(EffectsEditor), new PropertyMetadata(null));

    public object? Templates
    {
        get => GetValue(TemplatesProperty);
        set => SetValue(TemplatesProperty, value);
    }

    public static readonly DependencyProperty ShowsTemplatesProperty = DependencyProperty.Register(
        nameof(ShowsTemplates), typeof(bool), typeof(EffectsEditor), new PropertyMetadata(false));

    public bool ShowsTemplates
    {
        get => (bool) GetValue(ShowsTemplatesProperty);
        set => SetValue(ShowsTemplatesProperty, value);
    }

    public EffectsEditor()
    {
        InitializeComponent();
    }
}
