using GameLibrary.Models.TimeOfDay;
using GameLibrary.Utilities;
using Microsoft.UI.Xaml.Media;
using MercuryLibrary.WinUI3Components;
using Windows.UI;

namespace GameMaker.UX.Models.SystemPage;

/// <summary>
/// One time of day on the System page: its start hour, its tint and how far the night layers are lit. Edits go
/// straight onto the phase in the game settings.
/// </summary>
public partial class DayPhaseRow(DayPhaseSettings phase) : PropertyChangedUpdater
{
    #region Properties

    public string Name => phase.Phase.ToString();

    public double StartHour
    {
        get => phase.StartHour;
        set
        {
            if (double.IsNaN(value) || phase.StartHour == value) return;
            phase.StartHour = value;
            OnPropertyChanged();
        }
    }

    public double Lights
    {
        get => phase.Lights;
        set
        {
            if (double.IsNaN(value) || phase.Lights == value) return;
            phase.Lights = value;
            OnPropertyChanged();
        }
    }

    public Color Color
    {
        get => phase.Color.ToColorOr(Microsoft.UI.Colors.White);
        set
        {
            if (phase.Color == value.ToHex()) return;
            phase.Color = value.ToHex();
            Brush = new SolidColorBrush(value);
            OnPropertyChanged();
            OnPropertyChanged(nameof(Brush));
            OnPropertyChanged(nameof(Hex));
        }
    }

    public string Hex => Color.ToHex();

    public SolidColorBrush Brush { get; private set; } = new(phase.Color.ToColorOr(Microsoft.UI.Colors.White));

    #endregion
}
