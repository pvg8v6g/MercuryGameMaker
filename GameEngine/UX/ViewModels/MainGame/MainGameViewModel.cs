using System.Collections.ObjectModel;
using Windows.Foundation;
using VirtualKey = Windows.System.VirtualKey;
using GameEngine.Interface;
using GameEngine.Models.Battle;
using GameEngine.Scenes;
using GameEngine.Services.GameState;
using GameEngine.Services.Input;
using GameEngine.Services.Party;
using GameEngine.Services.Save;
using GameEngine.Services.Start;
using GameEngine.Services.Window;
using GameLibrary.Commands;
using GameLibrary.Models.GameMaps;
using GameLibrary.Services.GameData;
using GameLibrary.Utilities;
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
    DialogueWindow dialogueWindow,
    DialogueBubbles dialogueBubbles,
    VictoryScreen victoryScreen,
    GameOverScreen gameOverScreen,
    TitleScreen titleScreen,
    InfluenceNotes influenceNotes,
    SkitStage skitStage,
    SkitPrompt skitPrompt,
    SaveSlotScreen saveSlotScreen,
    TalkMenu talkMenu,
    TalkCheck talkCheck,
    SaveService saveService) : BaseViewModel
{
    #region Properties

    // its Nodes are swapped for a new list whenever the picture changes
    public Renderer Renderer => mapScene.Renderer;

    public DebugOverlay DebugOverlay => mapScene.DebugOverlay;

    public BattleHud BattleHud => battleHud;

    public DialogueWindow DialogueWindow => dialogueWindow;

    public DialogueBubbles DialogueBubbles => dialogueBubbles;

    public VictoryScreen VictoryScreen => victoryScreen;

    public GameOverScreen GameOverScreen => gameOverScreen;

    public TitleScreen TitleScreen => titleScreen;

    public InfluenceNotes InfluenceNotes => influenceNotes;

    public SkitStage SkitStage => skitStage;

    public SkitPrompt SkitPrompt => skitPrompt;

    public SaveSlotScreen SaveSlotScreen => saveSlotScreen;

    public TalkMenu TalkMenu => talkMenu;

    public TalkCheck TalkCheck => talkCheck;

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

        // a real game opens on the title screen; a test from the editor goes straight to its map
        if (!startService.IsTest)
        {
            titleScreen.Open();
            return;
        }

        await StartNewGame();
    }

    // a new game, the party is the game start's party
    private async Task StartNewGame()
    {
        if (startService.Find() is not { } start) return;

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
        // the title screen (and the slots over it) runs before any map is up
        if (titleScreen.IsActive)
        {
            switch (titleScreen.Update(mapScene.Camera))
            {
                case TitleChoice.NewGame:
                    StartNewGame().Forget();
                    break;
                case TitleChoice.Load load:
                    LoadGame(load.Slot).Forget();
                    break;
            }

            return;
        }

        mapScene.Update();
    }

    // a saved game: its state back in place, then its map with the player where they saved, facing the same way
    private async Task LoadGame(int slot)
    {
        if (saveService.Read(slot) is not { } save)
        {
            titleScreen.Open();
            return;
        }

        saveService.Restore(save);
        if (gameDataService.GameMaps.FirstOrDefault(x => x.Guid == save.MapGuid && !x.FolderOnly) is not { } map)
        {
            // the saved map is gone from the game data: the game start's map instead
            if (startService.Find() is { } start) await mapScene.Load(start.Map, start.Spawn);
            return;
        }

        await mapScene.Load(map, new SpawnPoint { Direction = save.PlayerDirection }, new Point(save.PlayerX, save.PlayerY));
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
