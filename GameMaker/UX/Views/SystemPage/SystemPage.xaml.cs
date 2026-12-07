using GameMaker.AppMain;
using GameMaker.UX.ViewModels.SystemPage;
using Microsoft.Extensions.DependencyInjection;

namespace GameMaker.UX.Views.SystemPage;

public partial class SystemPage
{
    public SystemPageViewModel ViewModel { get; }

    public SystemPage()
    {
        InitializeComponent();
        ViewModel = App.Services!.GetRequiredService<SystemPageViewModel>();
        DataContext = ViewModel;
    }
}
