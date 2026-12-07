using GameMaker.UX.Components.Popup;
using GameMaker.UX.ViewModels.Popups.ConversationPreview;

namespace GameMaker.UX.Views.Popups.ConversationPreview;

public partial class ConversationPreviewPopup : IPopupView
{
    #region Properties

    public ConversationPreviewViewModel ViewModel { get; }

    public PopupShell Shell => (PopupShell) Content;

    #endregion

    public ConversationPreviewPopup(ConversationPreviewViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }
}
