using GameMaker.AppMain;
using GameMaker.UX.ViewModels.RelationshipsPage;
using Microsoft.Extensions.DependencyInjection;

namespace GameMaker.UX.Views.RelationshipsPage;

public partial class RelationshipsPage
{
    public RelationshipsPageViewModel ViewModel { get; }

    public RelationshipsPage()
    {
        InitializeComponent();
        ViewModel = App.Services!.GetRequiredService<RelationshipsPageViewModel>();
        DataContext = ViewModel;
    }
}
