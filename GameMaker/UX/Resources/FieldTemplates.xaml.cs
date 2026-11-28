using Microsoft.UI.Xaml;

namespace GameMaker.UX.Resources;

/// <summary>
/// The field templates, merged into the app's resources (App.xaml). A class only so its templates can use x:Bind.
/// </summary>
public sealed partial class FieldTemplates : ResourceDictionary
{
    public FieldTemplates()
    {
        InitializeComponent();
    }
}
