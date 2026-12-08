using GameMaker.UX.Components.Popup;
using GameMaker.UX.ViewModels.Popups.ScriptImport;

namespace GameMaker.UX.Views.Popups.ScriptImport;

public partial class ScriptImportPopup : IPopupView
{
    #region Properties

    public ScriptImportViewModel ViewModel { get; }

    public PopupShell Shell => (PopupShell) Content;

    #endregion

    public ScriptImportPopup(ScriptImportViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }
}
