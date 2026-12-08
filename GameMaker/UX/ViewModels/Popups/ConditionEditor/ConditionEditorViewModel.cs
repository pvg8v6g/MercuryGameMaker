using System.Collections.ObjectModel;
using GameLibrary.Commands;
using GameLibrary.Enumerations;
using GameLibrary.Models.Conditions;
using GameLibrary.Models.Conversations;
using GameLibrary.Models.Fighter;
using GameLibrary.Models.Items;
using GameLibrary.Services.GameData;
using MercuryLibrary.WinUI3Components;

namespace GameMaker.UX.ViewModels.Popups.ConditionEditor;

public class ConditionEditorViewModel(Condition condition, IGameDataService gameDataService) : PropertyChangedUpdater
{
    #region Properties

    public Condition Condition { get; } = condition;

    public ObservableCollection<Fighter> Actors => gameDataService.Actors;

    public ObservableCollection<Conversation> Conversations => gameDataService.Conversations;

    // the actors with influence (Relationships page)
    public Fighter[] InfluenceActors =>
        [.. gameDataService.Actors.Where(x => gameDataService.Relationships.Entries.Any(entry => entry.Actor == x.Guid))];

    public bool HasNoInfluenceActors => InfluenceActors.Length == 0;

    // Influence and Influence Tier keep the actor's name for the list of conditions
    public Guid? InfluenceActorId
    {
        get => AsInfluence?.ActorId ?? AsTier?.ActorId;
        set
        {
            var name = Actors.FirstOrDefault(x => x.Guid == value)?.Name;
            if (AsInfluence is { } influence)
            {
                influence.ActorId = value;
                influence.ActorName = name;
            }

            if (AsTier is not { } tier) return;
            tier.ActorId = value;
            tier.ActorName = name;
            OnPropertyChanged(nameof(TierNames));
            OnPropertyChanged(nameof(TierIndex));
            SyncTierName();
        }
    }

    // the picked actor's tiers from the bottom, by their normal names
    public string[] TierNames => AsTier?.ActorId is { } actor && gameDataService.Relationships.Entries.FirstOrDefault(x => x.Actor == actor) is { } entry
        ? [.. entry.Tiers.OrderBy(x => x.From).Select(x => x.Name)]
        : [];

    // the tier picked, counting from 0 for the combo box (the condition keeps it counting from 1)
    public int TierIndex
    {
        get => AsTier is { } tier ? tier.Tier - 1 : -1;
        set
        {
            if (AsTier is not { } tier || value < 0) return;
            tier.Tier = value + 1;
            SyncTierName();
        }
    }

    // everything the party can carry besides equipment: consumables, cooking ingredients and crafting materials
    public Item[] CarriedItems =>
    [
        .. gameDataService.Consumables.Cast<Item>()
            .Concat(gameDataService.Ingredients)
            .Concat(gameDataService.Materials)
    ];

    public SelfSwitch[] SelfSwitches { get; } = Enum.GetValues<SelfSwitch>();

    public SelfSwitchCondition? AsSelfSwitch => Condition as SelfSwitchCondition;

    public SwitchCondition? AsSwitch => Condition as SwitchCondition;

    public VariableCondition? AsVariable => Condition as VariableCondition;

    public ItemCondition? AsItem => Condition as ItemCondition;

    public ActorCondition? AsActor => Condition as ActorCondition;

    public LevelCondition? AsLevel => Condition as LevelCondition;

    public SeenCondition? AsSeen => Condition as SeenCondition;

    public InfluenceCondition? AsInfluence => Condition as InfluenceCondition;

    public TierCondition? AsTier => Condition as TierCondition;

    public LocationCondition? AsLocation => Condition as LocationCondition;

    public bool IsSelfSwitch => Condition is SelfSwitchCondition;

    public bool IsSwitch => Condition is SwitchCondition;

    public bool IsVariable => Condition is VariableCondition;

    public bool IsItem => Condition is ItemCondition;

    public bool IsActor => Condition is ActorCondition;

    public bool IsLevel => Condition is LevelCondition;

    public bool IsSeen => Condition is SeenCondition;

    public bool IsInfluence => Condition is InfluenceCondition;

    public bool IsTier => Condition is TierCondition;

    public bool IsLocation => Condition is LocationCondition;

    public TimeCondition? AsTime => Condition as TimeCondition;

    public bool IsTime => Condition is TimeCondition;

    private void SyncTierName()
    {
        if (AsTier is not { } tier) return;
        var names = TierNames;
        tier.TierName = tier.Tier >= 1 && tier.Tier <= names.Length ? names[tier.Tier - 1] : null;
    }

    #endregion
}
