using GameLibrary.Commands;
using GameLibrary.Enumerations;
using GameLibrary.Models.GameMaps;
using GameLibrary.Utilities;
using MercuryLibrary.WinUI3Components;
using Windows.UI;

namespace GameMaker.UX.Models.Lights;

/// <summary>
/// One light in the editor, on a map or carried by a prop. Picking a kind applies its preset, and everything else binds
/// straight to the light. Remove takes it off whatever holds it.
/// </summary>
public class LightModel(MapLight light, Action<LightModel> remove) : PropertyChangedUpdater
{
    #region Properties

    public MapLight Light => light;

    public object Kind
    {
        get => light.Kind;
        set
        {
            if (value is not LightKind kind || light.Kind == kind) return;
            LightPresets.Apply(light, kind);
            OnPropertyChanged();
            OnPropertyChanged(nameof(PickerColor));
        }
    }

    public object Shows
    {
        get => light.Shows;
        set
        {
            if (value is not LayerShows shows || light.Shows == shows) return;
            light.Shows = shows;
            OnPropertyChanged();
        }
    }

    public Color PickerColor
    {
        get => light.Color.ToColorOr(Microsoft.UI.Colors.White);
        set
        {
            if (value == PickerColor) return;
            light.Color = value.ToHex();
            OnPropertyChanged();
        }
    }

    // the More section: the rest of the settings, hidden until asked for
    public bool ShowsMore
    {
        get;
        set => SetField(ref field, value);
    }

    #endregion

    #region Commands

    public RelayCommand RemoveCommand => field ??= new RelayCommand(() => remove(this));

    #endregion
}
