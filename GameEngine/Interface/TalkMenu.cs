using System.Collections.ObjectModel;
using GameEngine.Pages;
using GameEngine.Scenes;
using GameEngine.Services.GameState;
using GameEngine.Services.Input;
using GameEngine.Services.Talk;
using GameLibrary.Services.GameData;
using MercuryLibrary.WinUI3Components;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media;
using VirtualKey = Windows.System.VirtualKey;

namespace GameEngine.Interface;

/// <summary>
/// The talk menu (DialogueSystem.md 5): the party members walking with the leader, a marker on anyone with something new
/// to say. Picking one talks to them (the talk board decides what plays). Opens with T on the map while the player is
/// free, the talk board is on and talking isn't blocked here; it becomes the Talk entry of the game menu once there is
/// one. Up and Down move, Enter picks, Escape or T backs out. Runs on the game loop; the view shows it through its rows.
/// </summary>
public partial class TalkMenu(
    IInputService inputService,
    IGameDataService gameDataService,
    IGameStateService gameStateService,
    TalkBoardService talkBoardService,
    PageRunner pageRunner) : ScreenLayer
{
    #region Constants

    public const VirtualKey OpenKey = VirtualKey.T;

    #endregion

    #region Fields

    private readonly DispatcherQueue _dispatcher = DispatcherQueue.GetForCurrentThread();
    private readonly MenuKeys _keys = new(inputService);

    private volatile bool _active;
    private bool _openWasDown = true;
    private Guid[] _members = [];
    private int _cursor;

    #endregion

    #region Properties

    public override bool PausesGame => true;

    public ObservableCollection<TalkMenuRow> Rows { get; } = [];

    #endregion

    #region Methods

    /// <summary>Opens the menu when T has just gone down and talking is possible. Called from the map's update while it runs.</summary>
    public void TryOpen()
    {
        var down = inputService.IsDown(OpenKey);
        var pressed = down && !_openWasDown;
        _openWasDown = down;
        if (!pressed || _active || gameStateService.IsPlayerBusy || gameStateService.Battle is not null) return;
        if (!talkBoardService.IsOn || talkBoardService.IsBlocked) return;

        // everyone walking with the leader
        _members = [.. gameStateService.ActiveParty.Skip(1)];
        if (_members.Length == 0) return;

        _cursor = 0;
        _keys.Hold();
        _active = true;

        var rows = _members.Select(x => (Name: Name(x), New: talkBoardService.HasNew(x))).ToArray();
        _dispatcher.TryEnqueue(() =>
        {
            Rows.Clear();
            for (var i = 0; i < rows.Length; i++) Rows.Add(new TalkMenuRow(rows[i].Name, rows[i].New) { IsSelected = i == 0 });
            IsOpen = true;
        });
    }

    public override void Update(GameCamera camera)
    {
        if (!_active) return;

        var press = _keys.Read();
        var openDown = inputService.IsDown(OpenKey);
        var openPressed = openDown && !_openWasDown;
        _openWasDown = openDown;

        if (press.Cancel || openPressed)
        {
            Close();
            return;
        }

        if (press.Up || press.Down)
        {
            _cursor = (_cursor + (press.Up ? -1 : 1) + _members.Length) % _members.Length;
            var cursor = _cursor;
            _dispatcher.TryEnqueue(() =>
            {
                for (var i = 0; i < Rows.Count; i++) Rows[i].IsSelected = i == cursor;
            });
            return;
        }

        if (!press.Confirm) return;

        var actor = _members[_cursor];
        Close();
        pageRunner.Talk(actor);
    }

    #endregion

    #region Private Methods

    private string Name(Guid actor) =>
        gameStateService.Actors.GetValueOrDefault(actor)?.Name
        ?? gameDataService.Actors.FirstOrDefault(x => x.Guid == actor)?.Name
        ?? "?";

    private void Close()
    {
        _active = false;
        _dispatcher.TryEnqueue(() => IsOpen = false);
    }

    #endregion
}

/// <summary>One party member in the talk menu: their name, whether they have something new, and whether the cursor is on them. Ui thread only.</summary>
public partial class TalkMenuRow(string name, bool hasNew) : PropertyChangedUpdater
{
    #region Fields

    private static readonly Brush SelectedEdge = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0xF2, 0xD5, 0x8A));
    private static readonly Brush PlainEdge = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0x3A, 0x3F, 0x4A));
    private static readonly Brush SelectedFill = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0x2E, 0x2A, 0x22));
    private static readonly Brush PlainFill = new SolidColorBrush(Colors.Transparent);

    #endregion

    #region Properties

    public string Name { get; } = name;

    public bool HasNew { get; } = hasNew;

    public bool IsSelected
    {
        get;
        set
        {
            if (!SetField(ref field, value)) return;
            OnPropertyChanged(nameof(Edge));
            OnPropertyChanged(nameof(Fill));
        }
    }

    public Brush Edge => IsSelected ? SelectedEdge : PlainEdge;

    public Brush Fill => IsSelected ? SelectedFill : PlainFill;

    #endregion
}
