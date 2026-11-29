using System.Collections.ObjectModel;
using GameLibrary.Models.Balloons;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Graphics;
using GameLibrary.Services.Json;

namespace GameMaker.UX.ViewModels.BalloonIconsPage;

/// <summary>
/// The Balloon Icons page: each balloon is a named row of the balloon sheet and how fast it plays, shown in a card that
/// plays it and says how long it stays up. Patrols, page commands and movement routes pick balloons from this list.
/// </summary>
public partial class BalloonIconsPageViewModel(IGameDataService gameDataService, IGraphicsService graphicsService, IJsonService jsonService)
    : BaseViewModel<BalloonIcon>(jsonService)
{
    #region Fields

    private BalloonIcon? _watched;

    #endregion

    #region Properties

    public IGameDataService GameDataService => gameDataService;

    protected override ObservableCollection<BalloonIcon> EntityCollection => gameDataService.BalloonIcons;

    // where the sheet goes, shown until it is there
    public string SheetPath => graphicsService.GetBalloonsPath();

    public bool SheetMissing
    {
        get;
        private set => SetField(ref field, value);
    }

    public string Summary
    {
        get;
        private set => SetField(ref field, value);
    } = string.Empty;

    public IReadOnlyList<string> Problems
    {
        get;
        private set => SetField(ref field, value);
    } = [];

    public bool HasProblems
    {
        get;
        private set => SetField(ref field, value);
    }

    #endregion

    #region Actions

    protected override Task OnSelectedIndexChanged(int index)
    {
        if (_watched is not null) _watched.PropertyChanged -= OnBalloonChanged;
        _watched = SelectedEntity;
        if (_watched is not null) _watched.PropertyChanged += OnBalloonChanged;

        RefreshInsights();
        return Task.CompletedTask;
    }

    protected override Task LoadedAction()
    {
        SheetMissing = !File.Exists(SheetPath);
        RefreshInsights();
        return Task.CompletedTask;
    }

    #endregion

    #region Private methods

    private void OnBalloonChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => RefreshInsights();

    private void RefreshInsights()
    {
        if (SelectedEntity is not { } balloon)
        {
            Summary = string.Empty;
            Problems = [];
            HasProblems = false;
            return;
        }

        Summary = $"Plays row {balloon.Row + 1} of the balloon sheet once over a character's head, showing each frame for {balloon.FrameTime} ms. " +
                  (balloon.HoldTime > 0 ? $"The last frame stays up {Seconds(balloon.HoldTime)} more before it goes away." : "It goes away as soon as the last frame has shown.");

        var problems = new List<string>();
        if (SheetMissing) problems.Add($"There is no balloon sheet yet, so nothing shows in the game. It goes in {SheetPath}, one balloon per row with its frames left to right, every cell {BalloonIcon.CellSize} by {BalloonIcon.CellSize}.");
        if (string.IsNullOrWhiteSpace(balloon.Name)) problems.Add("It has no name, so it can't be told apart where balloons are picked. Name it above.");
        else if (gameDataService.BalloonIcons.Any(x => x != balloon && x.Name == balloon.Name)) problems.Add($"Another balloon is also called {balloon.Name}, so the two can't be told apart where balloons are picked. Rename one.");

        Problems = problems;
        HasProblems = problems.Count > 0;
    }

    private static string Seconds(int milliseconds) => milliseconds % 1000 == 0 ? $"{milliseconds / 1000} s" : $"{milliseconds / 1000.0:0.0#} s";

    #endregion
}
