using System.Diagnostics;
using GameLibrary.Models.GameMaps;
using GameMaker.Services.Dialogue;
using GameMaker.Services.Navigation;
using GameMaker.Tasks;

namespace GameMaker.Services.Testing;

public class TestLaunchService(INavigationService navigationService, IDialogueRenameService dialogueRenameService) : ITestLaunchService
{
    #region Properties

    // the engine is copied next to the editor when it builds (see BundleGameEngine in the project file)
    private static string EnginePath => Path.Combine(AppContext.BaseDirectory, "Engine", "GameEngine.exe");

    public bool CanLaunch => File.Exists(EnginePath);

    #endregion

    #region Methods

    public async Task Launch(GameMap map, bool windowed)
    {
        if (!CanLaunch) return;

        // the engine's StartService reads this, it opens the map at its test spawn
        await Start(windowed, "--test", map.Guid.ToString());
    }

    public async Task LaunchArteTest(Guid arte, Guid troop, Guid actor, bool windowed)
    {
        if (!CanLaunch) return;

        // the engine's StartService reads this, it opens on the troop's battle map and the battle starts
        await Start(windowed, "--test-arte", arte.ToString(), troop.ToString(), actor.ToString());
    }

    #endregion

    #region Private Methods

    // the engine plays the saved files, so the game is saved first
    private async Task Start(bool windowed, params string[] arguments)
    {
        await dialogueRenameService.OfferUpdates();
        await navigationService.ShowProgressPopup<SaveDataTask>("Saving Game Files");

        var startInfo = new ProcessStartInfo(EnginePath)
        {
            WorkingDirectory = Path.GetDirectoryName(EnginePath),
            UseShellExecute = false
        };

        foreach (var argument in arguments) startInfo.ArgumentList.Add(argument);
        if (windowed) startInfo.ArgumentList.Add("--windowed");
        Process.Start(startInfo);
    }

    #endregion
}
