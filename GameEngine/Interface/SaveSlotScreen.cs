using System.Collections.ObjectModel;
using GameEngine.Models.Save;
using GameEngine.Scenes;
using GameEngine.Services.Input;
using GameEngine.Services.Save;
using MercuryLibrary.WinUI3Components;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media;

namespace GameEngine.Interface;

public enum SaveSlotMode
{
    Save,
    Load
}

/// <summary>
/// The save slots (one screen for saving at a save point and for loading from the title screen): every slot with who
/// leads, their level, the map, the play time and when it was saved, or "Empty". Up and Down move, Enter picks, Escape
/// backs out. Saving writes the slot straight away and says so; loading only picks a slot that holds a save, and the
/// caller loads it. Runs on the game loop; the view shows it through its rows.
/// </summary>
public partial class SaveSlotScreen(IInputService inputService, SaveService saveService) : ScreenLayer
{
    #region Constants

    // after saving, "Saved." shows this long (or until a key) before the screen closes
    private const int SavedUpdates = 60;

    #endregion

    #region Fields

    private readonly DispatcherQueue _dispatcher = DispatcherQueue.GetForCurrentThread();
    private readonly MenuKeys _keys = new(inputService);

    private volatile bool _active;
    private SaveSlotMode _mode;
    private bool[] _filled = [];
    private int _cursor;
    private int _savedCounter;
    private int? _result;

    #endregion

    #region Properties

    public override bool PausesGame => true;

    // true from the moment it's opened until it closes: the save point and the title screen wait on this
    public bool IsActive => _active;

    public string Heading
    {
        get;
        private set => SetField(ref field, value);
    } = string.Empty;

    public string Message
    {
        get;
        private set
        {
            if (SetField(ref field, value)) OnPropertyChanged(nameof(HasMessage));
        }
    } = string.Empty;

    public bool HasMessage => Message.Length > 0;

    public ObservableCollection<SaveSlotRow> Rows { get; } = [];

    #endregion

    #region Methods

    /// <summary>Opens the slots, the cursor on the newest save (or the first slot). Called from the game loop.</summary>
    public void Open(SaveSlotMode mode)
    {
        _mode = mode;
        _result = null;
        _savedCounter = 0;
        _keys.Hold();

        var saves = Enumerable.Range(1, saveService.SlotCount).Select(saveService.Read).ToArray();
        _filled = [.. saves.Select(x => x is not null)];
        var newest = saves.Select((save, index) => (save, index)).Where(x => x.save is not null).MaxBy(x => x.save!.SavedAt);
        _cursor = newest.save is null ? 0 : newest.index;
        _active = true;

        var cursor = _cursor;
        _dispatcher.TryEnqueue(() =>
        {
            Heading = mode == SaveSlotMode.Save ? "Save the game" : "Load a game";
            Message = string.Empty;
            Rows.Clear();
            for (var i = 0; i < saves.Length; i++) Rows.Add(new SaveSlotRow(i + 1, saves[i]) { IsSelected = i == cursor });
            IsOpen = true;
        });
    }

    /// <summary>The slot picked (counting from 1), or null when the player backed out. Read once the screen has closed.</summary>
    public int? TakeResult()
    {
        var result = _result;
        _result = null;
        return result;
    }

    public override void Update(GameCamera camera)
    {
        if (!_active) return;

        var press = _keys.Read();

        // saved: the message shows a moment, then the screen closes
        if (_savedCounter > 0)
        {
            if (--_savedCounter == 0 || press.Confirm || press.Cancel) Close(_result);
            return;
        }

        if (press.Cancel)
        {
            Close(null);
            return;
        }

        if (press.Up || press.Down)
        {
            _cursor = (_cursor + (press.Up ? -1 : 1) + _filled.Length) % _filled.Length;
            var cursor = _cursor;
            _dispatcher.TryEnqueue(() =>
            {
                for (var i = 0; i < Rows.Count; i++) Rows[i].IsSelected = i == cursor;
            });
            return;
        }

        if (!press.Confirm) return;

        var slot = _cursor + 1;
        if (_mode == SaveSlotMode.Load)
        {
            // an empty slot has nothing to load
            if (_filled[_cursor]) Close(slot);
            return;
        }

        Save(slot);
    }

    #endregion

    #region Private Methods

    private void Save(int slot)
    {
        string message;
        try
        {
            saveService.Write(slot);
            _result = slot;
            message = "Saved.";
        }
        catch (Exception exception)
        {
            _result = null;
            message = $"The game couldn't be saved: {exception.Message}";
        }

        _savedCounter = SavedUpdates;
        var save = saveService.Read(slot);
        var index = slot - 1;
        _dispatcher.TryEnqueue(() =>
        {
            Message = message;
            if (index < Rows.Count && save is not null) Rows[index] = new SaveSlotRow(slot, save) { IsSelected = true };
        });
    }

    private void Close(int? result)
    {
        _result = result;
        _active = false;
        _dispatcher.TryEnqueue(() =>
        {
            IsOpen = false;
            Message = string.Empty;
        });
    }

    #endregion
}

/// <summary>One slot in the list: what's saved in it, or Empty, and whether the cursor is on it. Ui thread only.</summary>
public partial class SaveSlotRow(int number, SaveFile? save) : PropertyChangedUpdater
{
    #region Fields

    private static readonly Brush SelectedEdge = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0xF2, 0xD5, 0x8A));
    private static readonly Brush PlainEdge = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0x3A, 0x3F, 0x4A));
    private static readonly Brush SelectedFill = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0x2E, 0x2A, 0x22));
    private static readonly Brush PlainFill = new SolidColorBrush(Colors.Transparent);

    #endregion

    #region Properties

    public string Number { get; } = $"Slot {number}";

    public bool IsEmpty => save is null;

    public bool HasSave => save is not null;

    public string Leader { get; } = save is null ? "Empty" : $"{save.LeaderName}   Lv {save.LeaderLevel}";

    public string Place { get; } = save is null ? string.Empty : save.MapName;

    public string PlayTime { get; } = save is null ? string.Empty : $"{(int) save.PlayTime.TotalHours}:{save.PlayTime.Minutes:00}";

    public string SavedAt { get; } = save is null ? string.Empty : save.SavedAt.ToString("d MMM yyyy, HH:mm");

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
