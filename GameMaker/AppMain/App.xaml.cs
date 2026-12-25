using GameMaker.Services.Maps;
using GameMaker.Services.Dialogue;
using GameMaker.Services.Testing;
using GameLibrary.Utilities;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Graphics;
using GameLibrary.Services.Json;
using GameLibrary.Services.Location;
using GameLibrary.Services.Media;
using GameLibrary.Tasks;
using GameMaker.Services.Navigation;
using GameMaker.Tasks;
using GameMaker.UX.ViewModels.ActorsPage;
using GameMaker.UX.ViewModels.AnimationsPage;
using GameMaker.UX.ViewModels.ArtesPage;
using GameMaker.UX.ViewModels.AttributesPage;
using GameMaker.UX.ViewModels.DisciplinesPage;
using GameMaker.UX.ViewModels.BalloonIconsPage;
using GameMaker.UX.ViewModels.CommonEntitiesPage;
using GameMaker.UX.ViewModels.ElementsPage;
using GameMaker.UX.ViewModels.EnemiesPage;
using GameMaker.UX.ViewModels.EquipmentPage;
using GameMaker.UX.ViewModels.GrowthsPage;
using GameMaker.UX.ViewModels.TermsPage;
using GameMaker.UX.ViewModels.SystemPage;
using GameMaker.UX.ViewModels.BattleSettingsPage;
using GameMaker.UX.ViewModels.DialogueSettingsPage;
using GameMaker.UX.ViewModels.RelationshipsPage;
using GameMaker.UX.ViewModels.ConversationsPage;
using GameMaker.UX.ViewModels.HomeView;
using GameMaker.UX.ViewModels.ItemsPage;
using GameMaker.UX.ViewModels.IngredientsPage;
using GameMaker.UX.ViewModels.MaterialsPage;
using GameMaker.UX.ViewModels.MainPage;
using GameMaker.UX.ViewModels.MediaPlayerPage;
using GameMaker.UX.ViewModels.StatesPage;
using GameMaker.UX.ViewModels.PropsPage;
using GameMaker.UX.ViewModels.TopBar;
using GameMaker.UX.ViewModels.TroopsPage;
using GameMaker.UX.Views.ActorsPage;
using GameMaker.UX.Views.AnimationsPage;
using GameMaker.UX.Views.ArtesPage;
using GameMaker.UX.Views.AttributesPage;
using GameMaker.UX.Views.DisciplinesPage;
using GameMaker.UX.Views.BalloonIconsPage;
using GameMaker.UX.Views.CommonEntitiesPage;
using GameMaker.UX.Views.ElementsPage;
using GameMaker.UX.Views.EnemiesPage;
using GameMaker.UX.Views.EquipmentPage;
using GameMaker.UX.Views.GrowthsPage;
using GameMaker.UX.Views.TermsPage;
using GameMaker.UX.Views.SystemPage;
using GameMaker.UX.Views.BattleSettingsPage;
using GameMaker.UX.Views.DialogueSettingsPage;
using GameMaker.UX.Views.RelationshipsPage;
using GameMaker.UX.Views.ConversationsPage;
using GameMaker.UX.Views.HomeView;
using GameMaker.UX.Views.ItemsPage;
using GameMaker.UX.Views.IngredientsPage;
using GameMaker.UX.Views.MaterialsPage;
using GameMaker.UX.Views.MainPage;
using GameMaker.UX.Views.MainWindow;
using GameMaker.UX.Views.MediaPlayerPage;
using GameMaker.UX.Views.StatesPage;
using GameMaker.UX.Views.PropsPage;
using GameMaker.UX.Views.TopBar;
using GameMaker.UX.Views.TroopsPage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;

namespace GameMaker.AppMain;

public partial class App
{
    #region Fields

    private static ServiceProvider? ServiceProvider { get; set; }

    #endregion

    public static IServiceProvider? Services => ServiceProvider;

    public App()
    {
        var services = new ServiceCollection();

        #region Register View Models

        services.AddSingleton<TopBarViewModel>();
        services.AddSingleton<HomeViewViewModel>();
        services.AddSingleton<MainPageViewModel>();
        services.AddSingleton<ActorsPageViewModel>();
        services.AddSingleton<AttributesPageViewModel>();
        services.AddSingleton<ElementsPageViewModel>();
        services.AddSingleton<GrowthsPageViewModel>();
        services.AddSingleton<BalloonIconsPageViewModel>();
        services.AddSingleton<CommonEntitiesPageViewModel>();
        services.AddSingleton<TermsPageViewModel>();
        services.AddSingleton<SystemPageViewModel>();
        services.AddSingleton<BattleSettingsPageViewModel>();
        services.AddSingleton<DialogueSettingsPageViewModel>();
        services.AddSingleton<RelationshipsPageViewModel>();
        services.AddSingleton<ConversationsPageViewModel>();
        services.AddSingleton<DisciplinesPageViewModel>();
        services.AddSingleton<ArtesPageViewModel>();
        services.AddSingleton<EquipmentPageViewModel>();
        services.AddSingleton<ItemsPageViewModel>();
        services.AddSingleton<IngredientsPageViewModel>();
        services.AddSingleton<MaterialsPageViewModel>();
        services.AddSingleton<MediaPlayerPageViewModel>();
        services.AddSingleton<StatesPageViewModel>();
        services.AddSingleton<PropsPageViewModel>();
        services.AddSingleton<AnimationsPageViewModel>();
        services.AddSingleton<EnemiesPageViewModel>();
        services.AddSingleton<TroopsPageViewModel>();

        #endregion

        #region Register Views

        services.AddSingleton<MainWindow>();
        services.AddSingleton<HomeView>();
        services.AddSingleton<TopBar>();
        services.AddSingleton<MainPage>();
        services.AddSingleton<ActorsPage>();
        services.AddSingleton<AttributesPage>();
        services.AddSingleton<ElementsPage>();
        services.AddSingleton<GrowthsPage>();
        services.AddSingleton<BalloonIconsPage>();
        services.AddSingleton<CommonEntitiesPage>();
        services.AddSingleton<TermsPage>();
        services.AddSingleton<SystemPage>();
        services.AddSingleton<BattleSettingsPage>();
        services.AddSingleton<DialogueSettingsPage>();
        services.AddSingleton<RelationshipsPage>();
        services.AddSingleton<ConversationsPage>();
        services.AddSingleton<DisciplinesPage>();
        services.AddSingleton<ArtesPage>();
        services.AddSingleton<EquipmentPage>();
        services.AddSingleton<ItemsPage>();
        services.AddSingleton<IngredientsPage>();
        services.AddSingleton<MaterialsPage>();
        services.AddSingleton<MediaPlayerPage>();
        services.AddSingleton<StatesPage>();
        services.AddSingleton<PropsPage>();
        services.AddSingleton<AnimationsPage>();
        services.AddSingleton<EnemiesPage>();
        services.AddSingleton<TroopsPage>();

        #endregion

        #region Register Tasks

        services.AddSingleton<LoadDataTask>();
        services.AddSingleton<SaveDataTask>();

        #endregion

        #region Register Services

        services.AddSingleton<Func<Type, EngineTask>>(provider => taskType => (EngineTask) provider.GetRequiredService(taskType));
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<IMapEditService, MapEditService>();
        services.AddSingleton<IPropFillService, PropFillService>();
        services.AddSingleton<ITerrainService, TerrainService>();
        services.AddSingleton<ITestLaunchService, TestLaunchService>();
        services.AddSingleton<IDialogueRenameService, DialogueRenameService>();
        services.AddSingleton<ILocationService, LocationService>();
        services.AddSingleton<IGraphicsService, GraphicsService>();
        services.AddSingleton<IGameDataService, GameDataService>();
        services.AddSingleton<IJsonService, JsonService>();
        services.AddSingleton<IMediaService, MediaService>();
        services.AddSingleton<IAudioService, AudioService>();

        #endregion

        ServiceProvider = services.BuildServiceProvider();

        InitializeComponent();

        // nothing should fail unseen: the reason goes in crash.log next to the exe
        UnhandledException += (_, e) => WriteCrash(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => WriteCrash(e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) => WriteCrash(e.Exception);
        ForgetExtensions.Failed += WriteCrash;
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = Services?.GetRequiredService<MainWindow>();
        _window?.Activate();
    }

    private Window? _window;

    private static void WriteCrash(Exception? exception)
    {
        try
        {
            File.AppendAllText(Path.Combine(AppContext.BaseDirectory, "crash.log"), $"{DateTime.Now}\n{exception}\n\n");
        }
        catch (IOException)
        {
        }
    }
}
