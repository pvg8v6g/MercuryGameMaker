using GameMaker.AppMain;
using GameMaker.UX.ViewModels.BattleSettingsPage;
using Microsoft.Extensions.DependencyInjection;

namespace GameMaker.UX.Views.BattleSettingsPage;

public partial class BattleSettingsPage
{
    public BattleSettingsPageViewModel ViewModel { get; }

    public BattleSettingsPage()
    {
        InitializeComponent();
        ViewModel = App.Services!.GetRequiredService<BattleSettingsPageViewModel>();
        DataContext = ViewModel;
    }
}
