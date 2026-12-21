using GameMaker.UX.ViewModels.Popups.FillProps;
using GameLibrary.Tasks;
using GameMaker.UX.ViewModels.Popups.ActionEditor;
using GameMaker.UX.ViewModels.Popups.BranchActionEditor;
using GameMaker.UX.ViewModels.Popups.DialogueEditor;
using GameMaker.UX.ViewModels.Popups.SwitchEditor;
using GameMaker.UX.ViewModels.Popups.RandomLineEditor;
using GameMaker.UX.ViewModels.Popups.ConversationPreview;
using GameMaker.UX.ViewModels.Popups.ScriptImport;
using GameMaker.UX.ViewModels.Popups.AnimationEffects;
using GameMaker.UX.ViewModels.Popups.ConditionEditor;
using GameMaker.UX.ViewModels.Popups.EnemyArteEditor;
using GameMaker.UX.ViewModels.MainPage;
using GameMaker.UX.ViewModels.Popups.EntityEditor;
using GameMaker.UX.ViewModels.Popups.GameStart;
using GameMaker.UX.ViewModels.Popups.MapIdConflict;
using GameMaker.UX.ViewModels.Popups.MapSettings;
using GameMaker.UX.ViewModels.Popups.FrameSpanning;
using GameMaker.UX.ViewModels.Popups.MovementEditor;
using GameMaker.UX.ViewModels.Popups.MovementRouteEditor;
using Microsoft.UI.Xaml.Controls;

namespace GameMaker.Services.Navigation;

public interface INavigationService
{
    Frame? TopFrame { get; set; }

    Frame? ActiveFrame { get; set; }

    void SetTopBar<T>() where T : Page;

    void NavigateTo<T>() where T : Page;

    Task ShowProgressPopup<T>(string? label) where T : EngineTask;

    Task ShowAnimationEffectsPopup(AnimationEffectsPopupViewModel viewModel);

    Task<ContentDialogResult> ShowFrameSpanningPopup(FrameSpanningPopupViewModel viewModel);

    Task ShowEntityEditorPopup(EntityEditorViewModel viewModel);

    Task ShowMovementRouteEditorPopup(MovementRouteEditorViewModel viewModel);

    Task<ContentDialogResult> ShowMovementEditorPopup(MovementEditorViewModel viewModel);

    Task<ContentDialogResult> ShowConditionEditorPopup(ConditionEditorViewModel viewModel);

    Task<ContentDialogResult> ShowActionEditorPopup(ActionEditorViewModel viewModel);

    Task<ContentDialogResult> ShowBranchActionEditorPopup(BranchActionEditorViewModel viewModel);

    Task<ContentDialogResult> ShowDialogueEditorPopup(DialogueEditorViewModel viewModel);

    Task<ContentDialogResult> ShowSwitchEditorPopup(SwitchEditorViewModel viewModel);

    Task<ContentDialogResult> ShowRandomLineEditorPopup(RandomLineEditorViewModel viewModel);

    Task<ContentDialogResult> ShowConversationPreviewPopup(ConversationPreviewViewModel viewModel);

    Task<ContentDialogResult> ShowScriptImportPopup(ScriptImportViewModel viewModel);

    Task<ContentDialogResult> ShowEnemyArteEditorPopup(EnemyArteEditorViewModel viewModel);

    Task<ContentDialogResult> ShowMapSettingsPopup(MapSettingsViewModel viewModel);

    Task ShowMapLayersPopup(MainPageViewModel viewModel);

    Task ShowAreaEditorPopup(MainPageViewModel viewModel);

    Task ShowPropEditorPopup(MainPageViewModel viewModel);

    Task ShowPathEditorPopup(MainPageViewModel viewModel);

    Task ShowLightEditorPopup(MainPageViewModel viewModel);

    Task<ContentDialogResult> ShowMapIdConflictPopup(MapIdConflictViewModel viewModel);

    Task ShowGameStartPopup(GameStartViewModel viewModel);

    // the full path of a file the user picks, null when cancelled. extensions like ".json"
    Task<string?> PickFile(params string[] extensions);

    // the full paths of the files the user picks, empty when cancelled
    Task<IReadOnlyList<string>> PickFiles(params string[] extensions);

    // where to save a new file, starting with the suggested name; null when the writer cancels
    Task<string?> PickSaveFile(string suggestedName, string description, string extension);

    Task<ContentDialogResult> ShowFillPropsPopup(FillPropsViewModel viewModel);

    // a yes/no question, true for yes
    Task<bool> Confirm(string title, string message, string yes);

    // a simple message with an OK button
    Task ShowMessage(string title, string message);
}
