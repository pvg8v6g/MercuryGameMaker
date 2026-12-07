using System.Collections.ObjectModel;
using GameLibrary.Commands;
using GameLibrary.Models.Fighter;
using GameLibrary.Models.Balloons;
using GameLibrary.Models.Relationships;
using GameLibrary.Models.Skits;
using GameLibrary.Enumerations;
using Windows.System;
using GameLibrary.Services.GameData;
using GameMaker.UX.Models.RelationshipsPage;

namespace GameMaker.UX.ViewModels.RelationshipsPage;

/// <summary>
/// The Relationships page (DialogueSystem.md 3.5, Settings\Relationships.data): influence, how each character feels
/// about the player. One card for the module (on or off, and the "Rusk approves." notes), then one card per actor with
/// influence: its range and start, its tiers, the burned bridge and any other tier names used while a switch is on. The
/// talk board and skit cards say how party talks and skits are offered.
/// </summary>
public class RelationshipsPageViewModel(IGameDataService gameDataService) : BaseViewModel
{
    #region Properties

    // the settings are replaced when a game loads, so the page reads them fresh each time it opens
    public RelationshipSettings Settings => gameDataService.Relationships;

    // skits: how they're offered (Settings\Skits.data, DialogueSystem.md 11.7); replaced when a game loads too
    public SkitSettings Skits => gameDataService.Skits;

    // the keys a skit can be played and skipped with: letters, then the usual extra keys
    public VirtualKey[] SkitKeys { get; } =
    [
        .. Enumerable.Range(0, 26).Select(x => VirtualKey.A + x),
        VirtualKey.Tab, VirtualKey.Space, VirtualKey.Enter, VirtualKey.Escape, VirtualKey.Back
    ];

    public ScreenCorner[] Corners { get; } = Enum.GetValues<ScreenCorner>();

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
        OnPropertyChanged(nameof(Skits));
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
