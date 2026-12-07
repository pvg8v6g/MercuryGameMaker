using System.Collections.ObjectModel;
using GameEngine.Scenes;
using GameEngine.Services.Input;
using GameEngine.Services.Save;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Location;
using MercuryLibrary.WinUI3Components;

using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media;

namespace GameEngine.Interface;

/// <summary>What the player picked on the title screen.</summary>
public abstract record TitleChoice
{
    public sealed record NewGame : TitleChoice;

    public sealed record Load(int Slot) : TitleChoice;
}

/// <summary>
/// The title screen a game opens on (tests from the editor skip it): the game's title, then Continue, New Game and Quit.
/// Continue is greyed out until a save exists and opens the save slots to pick one. Runs before any map is loaded, so
/// the game loop drives it (and the slots over it) directly until the player has picked.
/// </summary>
public partial class TitleScreen(
    IGameDataService gameDataService,
    ILocationService locationService,
    IInputService inputService,
    SaveService saveService,
    SaveSlotScreen slots) : PropertyChangedUpdater
{
    #region Constants

    private const int Continue = 0;

    private const int NewGame = 1;

    private const int Quit = 2;

    #endregion

    #region Fields

    private readonly DispatcherQueue _dispatcher = DispatcherQueue.GetForCurrentThread();
    private readonly MenuKeys _keys = new(inputService);

    private volatile bool _active;
    private bool _canContinue;
    private bool _pickingSlot;
    private int _cursor;

    #endregion

    #region Properties

    // true while the title screen (or the slots over it) is up: the game loop drives it instead of the map
    public bool IsActive => _active;

    public bool IsOpen
    {
        get;
        private set => SetField(ref field, value);
    }

    public string GameTitle
    {
        get;
        private set => SetField(ref field, value);
    } = string.Empty;

    public ObservableCollection<TitleOption> Options { get; } = [];

    #endregion

    #region Methods

    /// <summary>Shows the title screen, the cursor on Continue when there's a save, else on New Game.</summary>
    public void Open()
    {
        _canContinue = saveService.HasAnySave();
        _cursor = _canContinue ? Continue : NewGame;
        _pickingSlot = false;
        _keys.Hold();
        _active = true;

        var title = gameDataService.GameSettings.GameTitle is { Length: > 0 } named
            ? named
            : Path.GetFileName(Path.TrimEndingDirectorySeparator(locationService.GameDirectory ?? string.Empty));
        var canContinue = _canContinue;
        var cursor = _cursor;
        _dispatcher.TryEnqueue(() =>
        {
            GameTitle = title;
            Options.Clear();
            Options.Add(new TitleOption("Continue", canContinue) { IsSelected = cursor == Continue });
            Options.Add(new TitleOption("New Game", true) { IsSelected = cursor == NewGame });
            Options.Add(new TitleOption("Quit", true) { IsSelected = cursor == Quit });
            IsOpen = true;
        });
    }

    /// <summary>Called from the game loop while the title screen is active: the player's pick once they've made one.</summary>
    public TitleChoice? Update(GameCamera camera)
    {
        if (!_active) return null;

        // the slots are up over the title: they take the keys until a slot is picked or the player backs out
        if (_pickingSlot)
        {
            slots.Update(camera);
            if (slots.IsActive) return null;

            _pickingSlot = false;
            _keys.Hold();
            if (slots.TakeResult() is not { } slot) return null;

            Close();
            return new TitleChoice.Load(slot);
        }

        var press = _keys.Read();
        if (press.Up || press.Down)
        {
            // Continue is skipped while there's nothing to continue
            do _cursor = (_cursor + (press.Up ? -1 : 1) + 3) % 3;
            while (_cursor == Continue && !_canContinue);

            var cursor = _cursor;
            _dispatcher.TryEnqueue(() =>
            {
                for (var i = 0; i < Options.Count; i++) Options[i].IsSelected = i == cursor;
            });
            return null;
        }

        if (!press.Confirm) return null;

        switch (_cursor)
        {
            case Continue:
                _pickingSlot = true;
                slots.Open(SaveSlotMode.Load);
                return null;
            case NewGame:
                Close();
                return new TitleChoice.NewGame();
            default:
                _dispatcher.TryEnqueue(() => Microsoft.UI.Xaml.Application.Current.Exit());
                return null;
        }
    }

    #endregion

    #region Private Methods

    private void Close()
    {
        _active = false;
        _dispatcher.TryEnqueue(() => IsOpen = false);
    }

    #endregion
}

/// <summary>One line of the title screen's menu. Ui thread only.</summary>
public partial class TitleOption(string text, bool isEnabled) : PropertyChangedUpdater
{
    #region Fields

    private static readonly Brush Highlight = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0xF2, 0xD5, 0x8A));
    private static readonly Brush Plain = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0xF3, 0xEE, 0xE2));
    private static readonly Brush Greyed = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0x6E, 0x69, 0x60));

    #endregion

    #region Properties

    public string Text { get; } = text;

    public bool IsSelected
    {
        get;
        set
        {
            if (!SetField(ref field, value)) return;
            OnPropertyChanged(nameof(Foreground));
            OnPropertyChanged(nameof(Marker));
        }
    }

    public Brush Foreground => !isEnabled ? Greyed : IsSelected ? Highlight : Plain;

    // the arrow beside the picked line
    public string Marker => IsSelected ? "▸" : string.Empty;

    #endregion
}
