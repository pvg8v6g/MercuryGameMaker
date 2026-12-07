using GameLibrary.Commands;
using GameLibrary.Utilities;
using Microsoft.UI.Xaml.Media;
using MercuryLibrary.WinUI3Components;
using Windows.UI;

namespace GameMaker.UX.Models.DialogueSettingsPage;

/// <summary>
/// One of the game's named text colours on the Dialogue page: the name a line writes ({color:red}) and the colour.
/// Every change is handed back so the settings are rebuilt from the rows.
/// </summary>
public partial class TextColorRow(string name, string hex, Action changed, Action<TextColorRow> remove) : PropertyChangedUpdater
{
    #region Properties

    public string Name
    {
        get;
        set
        {
            if (!SetField(ref field, value ?? string.Empty)) return;
            OnPropertyChanged(nameof(Sample));
            changed();
        }
    } = name;

    public Color Color
    {
        get;
        set
        {
            if (!SetField(ref field, value)) return;
            Brush = new SolidColorBrush(value);
            OnPropertyChanged(nameof(Brush));
            OnPropertyChanged(nameof(Hex));
            changed();
        }
    } = hex.ToColorOr(Microsoft.UI.Colors.White);

    public string Hex => Color.ToHex();

    public SolidColorBrush Brush { get; private set; } = new(hex.ToColorOr(Microsoft.UI.Colors.White));

    // how a line asks for it
    public string Sample => $"{{color:{Name.Trim()}}}";

    #endregion

    #region Commands

    public RelayCommand RemoveCommand => new(() => remove(this));

    #endregion
}
