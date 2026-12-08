using GameMaker.AppMain;
using GameMaker.UX.ViewModels.CommonEntitiesPage;
using Microsoft.Extensions.DependencyInjection;

namespace GameMaker.UX.Views.CommonEntitiesPage;

public partial class CommonEntitiesPage
{
    public CommonEntitiesPageViewModel ViewModel { get; }

    public CommonEntitiesPage()
    {
        InitializeComponent();
        ViewModel = App.Services!.GetRequiredService<CommonEntitiesPageViewModel>();
        DataContext = ViewModel;
    }
}
