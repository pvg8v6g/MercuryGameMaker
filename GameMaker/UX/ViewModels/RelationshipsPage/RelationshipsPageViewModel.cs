using System.Collections.ObjectModel;
using GameLibrary.Commands;
using GameLibrary.Models.Fighter;
using GameLibrary.Models.Balloons;
using GameLibrary.Models.Relationships;
using GameLibrary.Services.GameData;
using GameMaker.UX.Models.RelationshipsPage;

namespace GameMaker.UX.ViewModels.RelationshipsPage;

/// <summary>
/// The Relationships page (DialogueSystem.md 3.5, Settings\Relationships.data): influence, how each character feels
/// about the player. One card for the module (on or off, and the "Rusk approves." notes), then one card per actor with
/// influence: its range and start, its tiers, the burned bridge and any other tier names used while a switch is on.
/// </summary>
public class RelationshipsPageViewModel(IGameDataService gameDataService) : BaseViewModel
{
    #region Properties

    // the settings are replaced when a game loads, so the page reads them fresh each time it opens
    public RelationshipSettings Settings => gameDataService.Relationships;

    // the talk balloon is picked from the balloon icons (Balloon Icons page)
    public ObservableCollection<BalloonIcon> BalloonIcons => gameDataService.BalloonIcons;

    public ObservableCollection<RelationshipEntryRow> Entries { get; } = [];

    // the actors that don't have influence yet, to add one
    public ObservableCollection<Fighter> AddableActors { get; } = [];

    public bool HasAddableActors => AddableActors.Count > 0;

    public bool HasNoEntries => Entries.Count == 0;

    public Fighter? ActorToAdd
    {
        get;
        set => SetField(ref field, value);
    }

    #endregion

    #region Commands

    public RelayCommand AddEntryCommand => field ??= new RelayCommand(AddEntry);

    #endregion

    #region Actions

    protected override Task LoadedAction()
    {
        // a newly loaded game brings new settings, and actors may have been added or renamed since
        OnPropertyChanged(nameof(Settings));
        Rebuild();
        return Task.CompletedTask;
    }

    #endregion

    #region Private Methods

    private void Rebuild()
    {
        Entries.Clear();
        foreach (var entry in Settings.Entries) Entries.Add(Row(entry));
        RefreshAddable();
    }

    private RelationshipEntryRow Row(RelationshipEntry entry) =>
        new(entry, gameDataService.Actors.FirstOrDefault(x => x.Guid == entry.Actor)?.Name ?? "(actor not found)", Remove);

    private void AddEntry()
    {
        if (ActorToAdd is not { } actor) return;

        // the usual four tiers to start from, renamed to suit the character
        RelationshipEntry entry = new()
        {
            Actor = actor.Guid,
            Tiers =
            [
                new RelationshipTier { Name = "Distant", From = 0 },
                new RelationshipTier { Name = "Friendly", From = 25 },
                new RelationshipTier { Name = "Close", From = 50 },
                new RelationshipTier { Name = "Devoted", From = 75 }
            ]
        };
        Settings.Entries.Add(entry);
        Entries.Add(Row(entry));
        ActorToAdd = null;
        RefreshAddable();
    }

    private void Remove(RelationshipEntryRow row)
    {
        Settings.Entries.Remove(row.Entry);
        Entries.Remove(row);
        RefreshAddable();
    }

    private void RefreshAddable()
    {
        AddableActors.Clear();
        foreach (var actor in gameDataService.Actors.Where(x => Settings.Entries.All(entry => entry.Actor != x.Guid)).OrderBy(x => x.Id)) AddableActors.Add(actor);
        OnPropertyChanged(nameof(HasAddableActors));
        OnPropertyChanged(nameof(HasNoEntries));
    }

    #endregion
}
