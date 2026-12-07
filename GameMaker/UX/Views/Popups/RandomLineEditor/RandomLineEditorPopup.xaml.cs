using GameMaker.UX.Components.Popup;
using GameMaker.UX.ViewModels.Popups.RandomLineEditor;

namespace GameMaker.UX.Views.Popups.RandomLineEditor;

public partial class RandomLineEditorPopup : IPopupView
{
    #region Properties

    public RandomLineEditorViewModel ViewModel { get; }

    public PopupShell Shell => (PopupShell) Content;

    #endregion

    public RandomLineEditorPopup(RandomLineEditorViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }
}
