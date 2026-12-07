using GameMaker.AppMain;
using GameMaker.UX.ViewModels.ConversationsPage;
using Microsoft.Extensions.DependencyInjection;

namespace GameMaker.UX.Views.ConversationsPage;

public partial class ConversationsPage
{
    public ConversationsPageViewModel ViewModel { get; }

    public ConversationsPage()
    {
        InitializeComponent();
        ViewModel = App.Services!.GetRequiredService<ConversationsPageViewModel>();
        DataContext = ViewModel;
    }
}
