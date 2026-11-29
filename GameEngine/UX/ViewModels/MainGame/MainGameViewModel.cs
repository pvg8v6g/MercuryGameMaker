using System.Collections.ObjectModel;
using Windows.Foundation;
using VirtualKey = Windows.System.VirtualKey;
using GameEngine.Interface;
using GameEngine.Models.Battle;
using GameEngine.Scenes;
using GameEngine.Services.GameState;
using GameEngine.Services.Input;
using GameEngine.Services.Party;
using GameEngine.Services.Start;
using GameEngine.Services.Window;
using GameLibrary.Commands;
using GameLibrary.Services.GameData;
using GameLibrary.Utilities.Collections;
using MercuryLibrary.ImageComponents;

namespace GameEngine.UX.ViewModels.MainGame;

/// <summary>
/// The game being played on the map.
/// </summary>
public partial class MainGameViewModel(
    MapScene mapScene,
    IInputService inputService,
    IGameDataService gameDataService,
    IGameStateService gameStateService,
    IStartService startService,
    IWindowService windowService,
    PartyService partyService,
    BattleHud battleHud,
    VictoryScreen victoryScreen,
    GameOverScreen gameOverScreen) : BaseViewModel
{
    #region Properties

    // its Nodes are swapped for a new list whenever the picture changes
    public Renderer Renderer => mapScene.Renderer;

    public DebugOverlay DebugOverlay => mapScene.DebugOverlay;

    public BattleHud BattleHud => battleHud;

    public VictoryScreen VictoryScreen => victoryScreen;

    public GameOverScreen GameOverScreen => gameOverScreen;

    public double GameWidth => gameDataService.GameWidth;

    public double GameHeight => gameDataService.GameHeight;

    public Rect GameBounds => new(0, 0, GameWidth, GameHeight);

    public double FrameRate => gameDataService.FrameRate;

    #endregion

    #region Commands

    public RelayCommand<VirtualKey> KeyDownCommand => field ??= new RelayCommand<VirtualKey>(inputService.KeyPressed);

    public RelayCommand<VirtualKey> KeyUpCommand => field ??= new RelayCommand<VirtualKey>(inputService.KeyReleased);

    #endregion

    #region Actions

    protected override async Task LoadedAction()
    {
        // the page can load again, it only listens once
        windowService.GameResized -= GameResized;
        windowService.GameResized += GameResized;
        RefreshGameSize();
        if (startService.Find() is not { } start) return;

        // a new game, the party is the game start's party
        gameStateService.ActiveParty.Clear();
        gameStateService.ActiveParty.AddRange(gameDataService.GameStart.Party.Distinct());
        gameStateService.OwnedParty.UnionWith(gameDataService.GameStart.Party);
        if (startService.ArteTest is { } arteTest) PrepareArteTest(arteTest);

        await mapScene.Load(start.Map, start.Spawn);

        // the arte test's battle starts as soon as its map is up
        if (startService.ArteTest is { } test && gameDataService.Troops.ById(test.TroopId) is { } troop && gameDataService.GameMaps.ById(troop.BattleMapId) is { } battleMap)
        {
            gameStateService.BattleRequest = new BattleRequest(troop, battleMap);
        }
    }

    // the tester leads, the rest of the game start's party come along as dummies. The tester is at least at the level
    // it learns the arte, knows it whether or not its level list has it, and starts at full Life and Mana
    private void PrepareArteTest(Services.Start.ArteTest test)
    {
        List<Guid> party = [test.ActorId, .. gameDataService.GameStart.Party.Where(x => x != test.ActorId).Distinct()];
        gameStateService.ActiveParty.Clear();
        gameStateService.ActiveParty.AddRange(party);
        gameStateService.OwnedParty.UnionWith(party);

        if (partyService.Actor(test.ActorId) is not { } tester) return;

        var learnsAt = tester.LevelArtes.Where(x => x.ArteGuid == test.ArteId).Select(x => x.Level).DefaultIfEmpty(tester.Level).Min();
        if (learnsAt > tester.Level) partyService.SetLevel(tester, learnsAt);
        if (!tester.Artes.Contains(test.ArteId)) tester.Artes.Add(test.ArteId);
        tester.Life = tester.MaxLife;
        tester.Mana = tester.MaxMana;
    }

    protected override void Update()
    {
        mapScene.Update();
    }

    #endregion

    #region Methods

    private void GameResized(object? sender, EventArgs e)
    {
        RefreshGameSize();
    }

    private void RefreshGameSize()
    {
        OnPropertyChanged(nameof(GameWidth));
        OnPropertyChanged(nameof(GameHeight));
        OnPropertyChanged(nameof(GameBounds));
    }

    #endregion
}
