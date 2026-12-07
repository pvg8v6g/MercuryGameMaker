using System.Collections.ObjectModel;
using GameLibrary.Models;
using GameLibrary.Models.Actions;
using GameLibrary.Models.Artes;
using GameLibrary.Models.Disciplines;
using GameLibrary.Models.Fighter;
using GameLibrary.Models.Items;
using GameLibrary.Models.States;
using GameLibrary.Services.GameData;
using GameMaker.UX.Models.Choices;
using MercuryLibrary.WinUI3Components;

namespace GameMaker.UX.ViewModels.Popups.BranchActionEditor;

public class BranchActionEditorViewModel(BranchAction branch, IGameDataService gameDataService, IEnumerable<Entity>? mapEntities = null) : PropertyChangedUpdater
{
    #region Properties

    public BranchAction Branch { get; } = branch;

    public ObservableCollection<Fighter> Actors => gameDataService.Actors;

    public ObservableCollection<GameLibrary.Models.Conversations.Conversation> Conversations => gameDataService.Conversations;

    // Influence and Influence Tier: the actors with influence, and the picked actor's tiers from the bottom
    public Fighter[] InfluenceActors =>
        [.. gameDataService.Actors.Where(x => gameDataService.Relationships.Entries.Any(entry => entry.Actor == x.Guid))];

    public Guid? InfluenceActor
    {
        get => Branch.InfluenceConditionActor;
        set
        {
            if (Branch.InfluenceConditionActor == value) return;
            Branch.InfluenceConditionActor = value;
            OnPropertyChanged(nameof(InfluenceTierNames));
            OnPropertyChanged(nameof(InfluenceTierIndex));
        }
    }

    public string[] InfluenceTierNames => Branch.InfluenceConditionActor is { } actor
                                          && gameDataService.Relationships.Entries.FirstOrDefault(x => x.Actor == actor) is { } entry
        ? [.. entry.Tiers.OrderBy(x => x.From).Select(x => x.Name)]
        : [];

    // the tier counting from 0 for the combo box; the If keeps it counting from 1 in its value
    public int InfluenceTierIndex
    {
        get => (Branch.InfluenceConditionValue ?? 1) - 1;
        set
        {
            if (value >= 0) Branch.InfluenceConditionValue = value + 1;
        }
    }

    public ObservableCollection<Fighter> Enemies => gameDataService.Enemies;

    // everything the party can carry besides equipment: consumables, cooking ingredients and crafting materials
    public Item[] CarriedItems =>
    [
        .. gameDataService.Consumables.Cast<Item>()
            .Concat(gameDataService.Ingredients)
            .Concat(gameDataService.Materials)
    ];

    public ObservableCollection<Equipment> Equipment => gameDataService.Equipment;

    public ObservableCollection<Arte> Artes => gameDataService.Artes;

    public ObservableCollection<State> States => gameDataService.States;

    public ObservableCollection<Discipline> Disciplines => gameDataService.Disciplines;

    // the entity a condition looks at: this entity, the player, then the other entities on the map, so nobody has to
    // know an id
    public TargetChoice[] EntityTargets { get; } = TargetChoice.List(mapEntities ?? []);

    // the same without the player, who has no self switches
    public TargetChoice[] SelfSwitchTargets => field ??= [.. EntityTargets.Where(x => !x.Player)];

    public TargetChoice? SelfSwitchTarget
    {
        get => SelfSwitchTargets.FirstOrDefault(x => x.Id is not null && x.Id == Branch.SelfSwitchConditionEntity) ?? SelfSwitchTargets[0];
        set
        {
            if (value is null || value == SelfSwitchTarget) return;

            Branch.SelfSwitchConditionEntity = value.Id;
            OnPropertyChanged();
        }
    }

    public TargetChoice? EntityDirectionTarget
    {
        get => TargetChoice.Find(EntityTargets, Branch.EntityDirectionConditionPlayer, Branch.EntityDirectionConditionEntity);
        set
        {
            if (value is null || value == EntityDirectionTarget) return;

            Branch.EntityDirectionConditionPlayer = value.Player;
            Branch.EntityDirectionConditionEntity = value.Id;
            OnPropertyChanged();
        }
    }

    #endregion
}
