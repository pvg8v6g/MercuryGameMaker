using GameMaker.UX.Components.Popup;
using GameMaker.UX.ViewModels.Popups.DialogueEditor;

namespace GameMaker.UX.Views.Popups.DialogueEditor;

public partial class DialogueEditorPopup : IPopupView
{
    #region Properties

    public DialogueEditorViewModel ViewModel { get; }

    public PopupShell Shell => (PopupShell) Content;

    #endregion

    public DialogueEditorPopup(DialogueEditorViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }
}
