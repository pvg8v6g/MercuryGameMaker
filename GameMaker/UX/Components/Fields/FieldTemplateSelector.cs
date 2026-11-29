using GameMaker.UX.ViewModels.Fields;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace GameMaker.UX.Components.Fields;

/// <summary>
/// Picks the control for each kind of <see cref="EditorField"/>: the templates in FieldTemplates.xaml.
/// </summary>
public partial class FieldTemplateSelector : DataTemplateSelector
{
    public DataTemplate? Number { get; set; }

    public DataTemplate? Toggle { get; set; }

    public DataTemplate? Choice { get; set; }

    public DataTemplate? ToggleList { get; set; }

    public DataTemplate? ChanceList { get; set; }

    public DataTemplate? AmountList { get; set; }

    public DataTemplate? Picker { get; set; }

    protected override DataTemplate? SelectTemplateCore(object item) => item switch
    {
        NumberField => Number,
        ToggleField => Toggle,
        ChoiceField => Choice,
        ToggleListField => ToggleList,
        ChanceListField => ChanceList,
        AmountListField => AmountList,
        PickerField => Picker,
        _ => null
    };

    protected override DataTemplate? SelectTemplateCore(object item, DependencyObject container) => SelectTemplateCore(item);
}
