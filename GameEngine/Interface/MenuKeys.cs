using GameEngine.Services.Input;
using GameLibrary.Enumerations;
using VirtualKey = Windows.System.VirtualKey;

namespace GameEngine.Interface;

/// <summary>A menu's key presses this update: each counts once when it goes down, a held arrow repeats.</summary>
public readonly record struct MenuPress(bool Confirm, bool Cancel, bool Up, bool Down);

/// <summary>
/// Reads the keys a menu takes (the title screen, the save slots): Enter or Space to pick, Escape to go back, the arrows
/// to move. A key counts when it goes down, so one held from before the menu opened does nothing until it's let go.
/// </summary>
public class MenuKeys(IInputService inputService)
{
    #region Constants

    // a held arrow repeats after this many updates, then every few
    private const int RepeatDelay = 18;

    private const int RepeatRate = 5;

    #endregion

    #region Fields

    private bool _confirmWasDown = true;
    private bool _cancelWasDown = true;
    private Direction? _lastDirection;
    private int _repeat;

    #endregion

    #region Methods

    /// <summary>Counts every key as already down, so the press that opened the menu doesn't also pick in it.</summary>
    public void Hold()
    {
        _confirmWasDown = true;
        _cancelWasDown = true;
        _lastDirection = inputService.Direction;
        _repeat = 0;
    }

    public MenuPress Read()
    {
        var confirmDown = inputService.Enter || inputService.IsDown(VirtualKey.Space);
        var confirm = confirmDown && !_confirmWasDown;
        _confirmWasDown = confirmDown;

        var cancelDown = inputService.Escape;
        var cancel = cancelDown && !_cancelWasDown;
        _cancelWasDown = cancelDown;

        var direction = inputService.Direction is Direction.Up or Direction.Down ? inputService.Direction : null;
        var moves = false;
        if (direction != _lastDirection)
        {
            _repeat = 0;
            moves = direction is not null;
        }
        else if (direction is not null && ++_repeat >= RepeatDelay && (_repeat - RepeatDelay) % RepeatRate == 0)
        {
            moves = true;
        }

        _lastDirection = direction;
        return new MenuPress(confirm, cancel, moves && direction == Direction.Up, moves && direction == Direction.Down);
    }

    #endregion
}
