using System.Collections.ObjectModel;
using System.Text.Json;
using GameLibrary.Commands;
using GameLibrary.Models;
using GameLibrary.Models.Actions;
using GameLibrary.Models.Movements;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Json;
using GameMaker.Services.Navigation;
using GameMaker.UX.Components.EngineListView;
using GameMaker.UX.ViewModels.Popups.MovementEditor;
using MercuryLibrary.WinUI3Components;
using Microsoft.UI.Xaml.Controls;

namespace GameMaker.UX.ViewModels.Popups.MovementRouteEditor;

public class MovementRouteEditorViewModel(
    EntityMovementAction action,
    IReadOnlyList<Entity> mapEntities,
    IGameDataService gameDataService,
    INavigationService navigationService) : PropertyChangedUpdater
{
    #region Properties

    public ObservableCollection<Movement> Route => action.Route;

    public bool WaitForCompletion
    {
        get => action.WaitForCompletion;
        set
        {
            if (action.WaitForCompletion == value) return;
            action.WaitForCompletion = value;
            OnPropertyChanged();
        }
    }

    public bool SkipIfInterrupted
    {
        get => action.SkipIfInterrupted;
        set
        {
            if (action.SkipIfInterrupted == value) return;
            action.SkipIfInterrupted = value;
            OnPropertyChanged();
        }
    }

    public bool Repeat
    {
        get => action.Repeat;
        set
        {
            if (action.Repeat == value) return;
            action.Repeat = value;

            // a repeating route never finishes, so the page can't wait for it
            if (value) WaitForCompletion = false;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanWaitForCompletion));
        }
    }

    public bool CanWaitForCompletion => !action.Repeat;

    public int SelectedMovementIndex
    {
        get;
        set => SetField(ref field, value);
    } = -1;

    public Movement? CopiedMovement
    {
        get;
        private set => SetField(ref field, value);
    }

    public IReadOnlyList<EngineListNewOption> MovementNewOptions =>
    [
        new()
        {
            Text = "Move",
            Children =
            [
                new() { Text = "Move", Command = AddMovementCommand, CommandParameter = "Move" },
                new() { Text = "Move Toward", Command = AddMovementCommand, CommandParameter = "MoveToward" },
                new() { Text = "Move Away", Command = AddMovementCommand, CommandParameter = "MoveAway" },
                new() { Text = "Step Forward", Command = AddMovementCommand, CommandParameter = "StepForward" },
                new() { Text = "Step Backward", Command = AddMovementCommand, CommandParameter = "StepAway" },
                new() { Text = "Place Randomly", Command = AddMovementCommand, CommandParameter = "PlaceRandomly" }
            ]
        },
        new()
        {
            Text = "Turn",
            Children =
            [
                new() { Text = "Turn", Command = AddMovementCommand, CommandParameter = "Turn" },
                new() { Text = "Turn 180", Command = AddMovementCommand, CommandParameter = "Turn180" },
                new() { Text = "Turn Toward", Command = AddMovementCommand, CommandParameter = "TurnToward" },
                new() { Text = "Turn Away", Command = AddMovementCommand, CommandParameter = "TurnAway" }
            ]
        },
        new()
        {
            Text = "Appearance",
            Children =
            [
                new() { Text = "Set Speed", Command = AddMovementCommand, CommandParameter = "Speed" },
                new() { Text = "Set Opacity", Command = AddMovementCommand, CommandParameter = "Opacity" },
                new() { Text = "Set Blend Mode", Command = AddMovementCommand, CommandParameter = "Blend" },
                new() { Text = "Set Character Image", Command = AddMovementCommand, CommandParameter = "CharacterImage" },
                new() { Text = "Balloon Icon", Command = AddMovementCommand, CommandParameter = "Balloon" },
                new() { Text = "Play Animation", Command = AddMovementCommand, CommandParameter = "Animation" },
                new() { Text = "Stepping Animation On", Command = AddMovementCommand, CommandParameter = "Stepping" },
                new() { Text = "Stepping Animation Off", Command = AddMovementCommand, CommandParameter = "SteppingOff" },
                new() { Text = "Direction Fix On", Command = AddMovementCommand, CommandParameter = "DirectionFix" },
                new() { Text = "Direction Fix Off", Command = AddMovementCommand, CommandParameter = "DirectionFixOff" },
                new() { Text = "Through On", Command = AddMovementCommand, CommandParameter = "Through" },
                new() { Text = "Through Off", Command = AddMovementCommand, CommandParameter = "ThroughOff" }
            ]
        },
        new() { Text = "Wait", Command = AddMovementCommand, CommandParameter = "Wait" },
        // the steps only an arte's projectile acts on in a battle
        new()
        {
            Text = "Projectile",
            Children =
            [
                new() { Text = "Detonate", Command = AddMovementCommand, CommandParameter = "Detonate" },
                new() { Text = "Hit", Command = AddMovementCommand, CommandParameter = "Hit" },
                new() { Text = "Activate Arte", Command = AddMovementCommand, CommandParameter = "ActivateArte" },
                new() { Text = "Activate Random Arte", Command = AddMovementCommand, CommandParameter = "ActivateRandomArte" },
                new() { Text = "Move Toward Fighter", Command = AddMovementCommand, CommandParameter = "MoveTowardFighter" }
            ]
        }
    ];

    #endregion

    #region Relays

    public AsyncRelayCommand<string> AddMovementCommand => new(AddMovement);

    public AsyncRelayCommand EditMovementCommand => new(EditMovement);

    public RelayCommand CopyMovementCommand => new(CopyMovement);

    public RelayCommand PasteMovementCommand => new(PasteMovement);

    public RelayCommand DeleteMovementCommand => new(DeleteMovement);

    #endregion

    #region Actions

    private async Task AddMovement(string key)
    {
        var movement = CreateMovement(key);
        if (movement is null) return;

        // a new move step starts at one tile's worth of walking steps
        if (movement is StepCountMovement step) step.Steps = gameDataService.Division;

        // anything with settings or an entity to pick opens its editor, the rest is added as it is
        if (IsEditable(movement))
        {
            var result = await ShowEditor(movement);
            if (result != ContentDialogResult.Primary) return;
        }

        Route.Add(movement);
        SelectedMovementIndex = Route.Count - 1;
    }

    private async Task EditMovement()
    {
        var movement = SelectedMovement();
        if (movement is null) return;
        if (!IsEditable(movement)) return;

        await ShowEditor(movement);
    }

    private void CopyMovement()
    {
        CopiedMovement = SelectedMovement();
    }

    private void PasteMovement()
    {
        if (CopiedMovement is null) return;

        var json = JsonSerializer.Serialize<Movement>(CopiedMovement);
        var clone = JsonSerializer.Deserialize<Movement>(json);
        if (clone is null) return;

        clone.Guid = Guid.NewGuid();
        Route.Add(clone);
        SelectedMovementIndex = Route.Count - 1;
    }

    private void DeleteMovement()
    {
        var index = SelectedMovementIndex;
        if (index < 0 || index >= Route.Count) return;

        Route.RemoveAt(index);

        if (Route.Count == 0)
        {
            SelectedMovementIndex = -1;
        }
        else if (index >= Route.Count)
        {
            SelectedMovementIndex = Route.Count - 1;
        }
        else
        {
            SelectedMovementIndex = index;
        }
    }

    #endregion

    #region Private methods

    private Movement? SelectedMovement()
    {
        if (SelectedMovementIndex < 0 || SelectedMovementIndex >= Route.Count) return null;
        return Route[SelectedMovementIndex];
    }

    private async Task<ContentDialogResult> ShowEditor(Movement movement)
    {
        var viewModel = new MovementEditorViewModel(movement, gameDataService.Artes, gameDataService.Animations, mapEntities, gameDataService.BalloonIcons, gameDataService.Division);
        var result = await navigationService.ShowMovementEditorPopup(viewModel);
        viewModel.Close();
        return result;
    }

    private static bool IsEditable(Movement movement) => movement.HasEntityTarget || IsParameterized(movement);

    private static bool IsParameterized(Movement movement) => movement is
        BalloonMovement or
        TurnTowardEntityMovement or
        TurnAwayEntityMovement or
        StepCountMovement or
        MoveTowardMovement or
        MoveAwayMovement or
        SpeedMovement or
        OpacityMovement or
        WaitMovement or
        TurnMovement or
        BlendModeMovement or
        CharacterImageMovement or
        ActivateArteMovement or
        ActivateRandomArteMovement or
        MoveTowardFighterMovement or
        AnimationMovement;

    private static Movement? CreateMovement(string key) => key switch
    {
        "Move" => new MoveMovement(),
        "MoveToward" => new MoveTowardMovement(),
        "MoveAway" => new MoveAwayMovement(),
        "StepForward" => new StepForwardMovement(),
        "StepAway" => new StepAwayMovement(),
        "Speed" => new SpeedMovement(),
        "Turn" => new TurnMovement(),
        "Turn180" => new Turn180Movement(),
        "TurnToward" => new TurnTowardEntityMovement(),
        "TurnAway" => new TurnAwayEntityMovement(),
        "Stepping" => new SteppingMovement(),
        "SteppingOff" => new SteppingMovement { Disabled = true },
        "DirectionFix" => new DirectionFixMovement(),
        "DirectionFixOff" => new DirectionFixMovement { Disabled = true },
        "Opacity" => new OpacityMovement(),
        "Through" => new ThroughMovement(),
        "ThroughOff" => new ThroughMovement { Disabled = true },
        "Blend" => new BlendModeMovement(),
        "CharacterImage" => new CharacterImageMovement(),
        "Balloon" => new BalloonMovement(),
        "Wait" => new WaitMovement(),
        "Detonate" => new DetonateMovement(),
        "ActivateArte" => new ActivateArteMovement(),
        "ActivateRandomArte" => new ActivateRandomArteMovement(),
        "Hit" => new HitMovement(),
        "MoveTowardFighter" => new MoveTowardFighterMovement(),
        "PlaceRandomly" => new PlaceRandomlyMovement(),
        "Animation" => new AnimationMovement(),
        _ => null
    };

    #endregion
}
