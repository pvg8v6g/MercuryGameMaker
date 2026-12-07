using GameMaker.AppMain;
using GameMaker.UX.ViewModels.DialogueSettingsPage;
using Microsoft.Extensions.DependencyInjection;

namespace GameMaker.UX.Views.DialogueSettingsPage;

public partial class DialogueSettingsPage
{
    public DialogueSettingsPageViewModel ViewModel { get; }

    public DialogueSettingsPage()
    {
        InitializeComponent();
        ViewModel = App.Services!.GetRequiredService<DialogueSettingsPageViewModel>();
        DataContext = ViewModel;
    }
}
