using GameMaker.UX.Components.Popup;
using GameMaker.UX.ViewModels.MainPage;

namespace GameMaker.UX.Views.Popups.LightEditor;

public partial class LightEditorPopup : IPopupView
{
    #region Properties

    public MainPageViewModel ViewModel { get; }

    public PopupShell Shell => (PopupShell) Content;

    #endregion

    public LightEditorPopup(MainPageViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }
}
