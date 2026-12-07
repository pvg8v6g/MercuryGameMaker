using GameMaker.UX.Components.Popup;
using GameMaker.UX.ViewModels.Popups.SwitchEditor;

namespace GameMaker.UX.Views.Popups.SwitchEditor;

public partial class SwitchEditorPopup : IPopupView
{
    #region Properties

    public SwitchEditorViewModel ViewModel { get; }

    public PopupShell Shell => (PopupShell) Content;

    #endregion

    public SwitchEditorPopup(SwitchEditorViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }
}
