using System.Collections.ObjectModel;
using GameLibrary.Commands;
using GameLibrary.Models;
using GameLibrary.Models.Actions;
using GameLibrary.Models.Animations;
using GameLibrary.Models.Artes;
using GameLibrary.Models.Conversations;
using GameLibrary.Models.Fighter;
using GameLibrary.Models.GameMaps;
using GameLibrary.Models.Items;
using GameLibrary.Models.States;
using GameLibrary.Models.Troops;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Graphics;
using GameLibrary.Utilities;
using GameMaker.UX.Models.Choices;
using GameMaker.UX.Models.MapSpot;
using GameMaker.UX.Models.Weathers;
using GameMaker.UX.Utilities;
using MercuryLibrary.WinUI3Components;
using Attribute = GameLibrary.Models.Attributes.Attribute;

namespace GameMaker.UX.ViewModels.Popups.ActionEditor;

public class ActionEditorViewModel(
    PageAction action,
    IGameDataService gameDataService,
    IEnumerable<Entity>? mapEntities = null,
    string[]? bgsFiles = null,
    string[]? sfxFiles = null,
    IGraphicsService? graphicsService = null,
    string? graphicsDirectory = null,
    GameMap? homeMap = null,
    string? mediaDirectory = null) : PropertyChangedUpdater
{
    #region Properties

    public PageAction Action { get; } = action;

    public ObservableCollection<Fighter> Actors => gameDataService.Actors;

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

    public ObservableCollection<Attribute> Attributes => gameDataService.Attributes;

    public ObservableCollection<State> States => gameDataService.States;

    public ObservableCollection<Animation> Animations => gameDataService.Animations;

    public ObservableCollection<Troop> Troops => gameDataService.Troops;

    public ObservableCollection<Conversation> Conversations => gameDataService.Conversations;

    // the actors with influence (Relationships page), for Change Influence and Set Influence
    public Fighter[] InfluenceActors =>
        [.. gameDataService.Actors.Where(x => gameDataService.Relationships.Entries.Any(entry => entry.Actor == x.Guid))];

    public bool HasNoInfluenceActors => InfluenceActors.Length == 0;

    // folders only organize the map tree, entities can only be transferred to real maps
    public GameMap[] GameMaps => [.. gameDataService.GameMaps.Where(x => !x.FolderOnly).OrderBy(x => x.Id)];

    // Transfer Entity: the map to pick the spot on, the ghost of the player's feet follows the pointer
    public MapSpotPreview? TransferSpot { get; } = CreateTransferSpot(action, gameDataService, graphicsService, graphicsDirectory, homeMap);

    #endregion

    #region Typed accessors

    public WaitAction? AsWait => Action as WaitAction;

    public PlayConversationAction? AsPlayConversation => Action as PlayConversationAction;

    public ChangeInfluenceAction? AsChangeInfluence => Action as ChangeInfluenceAction;

    public SetInfluenceAction? AsSetInfluence => Action as SetInfluenceAction;

    public TalkAction? AsTalk => Action as TalkAction;

    public LocationTagAction? AsLocationTag => Action as LocationTagAction;

    public MoneyAction? AsMoney => Action as MoneyAction;

    public ChangeItemAction? AsChangeItem => Action as ChangeItemAction;

    public ActorNameAction? AsActorName => Action as ActorNameAction;

    public ActorDescriptionAction? AsActorDescription => Action as ActorDescriptionAction;

    public ActorLifeAction? AsActorLife => Action as ActorLifeAction;

    public ActorManaAction? AsActorMana => Action as ActorManaAction;

    public ActorExperienceAction? AsActorExperience => Action as ActorExperienceAction;

    public ActorLevelAction? AsActorLevel => Action as ActorLevelAction;

    public ActorAttributeAction? AsActorAttribute => Action as ActorAttributeAction;

    public ActorArteAction? AsActorArte => Action as ActorArteAction;

    public ActorEquipmentAction? AsActorEquipment => Action as ActorEquipmentAction;

    public ActorImageAction? AsActorImage => Action as ActorImageAction;

    public ActorStateAction? AsActorState => Action as ActorStateAction;

    public EntityAnimationAction? AsEntityAnimation => Action as EntityAnimationAction;

    public EntityBalloonIconAction? AsEntityBalloonIcon => Action as EntityBalloonIconAction;

    public EntityEraseAction? AsEntityErase => Action as EntityEraseAction;

    public EntityOpacityAction? AsEntityOpacity => Action as EntityOpacityAction;

    public EntityTintAction? AsEntityTint => Action as EntityTintAction;

    public EntityStateAction? AsEntityState => Action as EntityStateAction;

    public EntityTransferAction? AsEntityTransfer => Action as EntityTransferAction;

    public FadeMediaAction? AsFadeMedia => Action as FadeMediaAction;

    public FlowAction? AsFlow => Action as FlowAction;

    public InitiateBattleAction? AsInitiateBattle => Action as InitiateBattleAction;

    public MenuAccessAction? AsMenuAccess => Action as MenuAccessAction;

    public MenuAction? AsMenu => Action as MenuAction;

    public PartyAction? AsParty => Action as PartyAction;

    public PlayMediaAction? AsPlayMedia => Action as PlayMediaAction;

    public RecoverAction? AsRecover => Action as RecoverAction;

    public SaveAction? AsSave => Action as SaveAction;

    public ScreenFadeAction? AsScreenFade => Action as ScreenFadeAction;

    public WeatherAction? AsWeather => Action as WeatherAction;

    // the weather Set Weather changes to, its sound picked from the BGS folder
    public WeatherEditorModel? WeatherModel => field ??= Action is WeatherAction weather ? new WeatherEditorModel(weather.Weather, bgsFiles ?? [], sfxFiles ?? []) : null;

    public ScrollMapAction? AsScrollMap => Action as ScrollMapAction;

    public ShopAction? AsShop => Action as ShopAction;

    #endregion

    #region Type checks

    public bool IsWait => Action is WaitAction;

    public bool IsMoney => Action is MoneyAction;

    public bool IsChangeItem => Action is ChangeItemAction;

    public bool IsActorName => Action is ActorNameAction;

    public bool IsActorDescription => Action is ActorDescriptionAction;

    public bool IsActorLife => Action is ActorLifeAction;

    public bool IsActorMana => Action is ActorManaAction;

    public bool IsActorExperience => Action is ActorExperienceAction;

    public bool IsActorLevel => Action is ActorLevelAction;

    public bool IsActorAttribute => Action is ActorAttributeAction;

    public bool IsActorArte => Action is ActorArteAction;

    public bool IsActorEquipment => Action is ActorEquipmentAction;

    public bool IsActorImage => Action is ActorImageAction;

    public bool IsActorState => Action is ActorStateAction;

    public bool IsEntityAnimation => Action is EntityAnimationAction;

    public bool IsEntityBalloonIcon => Action is EntityBalloonIconAction;

    public bool IsEntityErase => Action is EntityEraseAction;

    public bool IsEntityOpacity => Action is EntityOpacityAction;

    public bool IsEntityTint => Action is EntityTintAction;

    public bool IsEntityState => Action is EntityStateAction;

    public bool IsEntityTransfer => Action is EntityTransferAction;

    public bool IsExitProcessing => Action is ExitProcessingAction;

    public bool IsFadeMedia => Action is FadeMediaAction;

    public bool IsFlow => Action is FlowAction;

    public bool IsGameOver => Action is GameOverAction;

    public bool IsInitiateBattle => Action is InitiateBattleAction;

    public bool IsPlayConversation => Action is PlayConversationAction;

    public bool IsChangeInfluence => Action is ChangeInfluenceAction;

    public bool IsSetInfluence => Action is SetInfluenceAction;

    public bool IsTalk => Action is TalkAction;

    public bool IsLocationTag => Action is LocationTagAction;

    public bool IsMenuAccess => Action is MenuAccessAction;

    public bool IsMenu => Action is MenuAction;

    public bool IsParty => Action is PartyAction;

    public bool IsPlayMedia => Action is PlayMediaAction;

    public bool IsRecover => Action is RecoverAction;

    public bool IsSave => Action is SaveAction;

    public bool IsScreenFade => Action is ScreenFadeAction;

    public bool IsScrollMap => Action is ScrollMapAction;

    public bool IsShop => Action is ShopAction;

    public bool IsWeather => Action is WeatherAction;

    public TimeOfDayAction? AsTimeOfDay => Action as TimeOfDayAction;

    public bool IsTimeOfDay => Action is TimeOfDayAction;

    public WaterLevelAction? AsWaterLevel => Action as WaterLevelAction;

    public bool IsWaterLevel => Action is WaterLevelAction;

    public WaterSplashAction? AsWaterSplash => Action as WaterSplashAction;

    public bool IsWaterSplash => Action is WaterSplashAction;

    public PropWaterAction? AsPropWater => Action as PropWaterAction;

    public bool IsPropWater => Action is PropWaterAction;

    public SetLightAction? AsSetLight => Action as SetLightAction;

    public bool IsSetLight => Action is SetLightAction;

    // named lights, or the leader's lantern
    public object SetLightTarget
    {
        get => AsSetLight?.Target ?? GameLibrary.Enumerations.LightTarget.Named;
        set
        {
            if (AsSetLight is null || value is not GameLibrary.Enumerations.LightTarget target || AsSetLight.Target == target) return;
            AsSetLight.Target = target;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SetLightIsNamed));
            OnPropertyChanged(nameof(SetLightIsLeader));
        }
    }

    public bool SetLightIsNamed => AsSetLight?.Target != GameLibrary.Enumerations.LightTarget.Leader;

    public bool SetLightIsLeader => AsSetLight?.Target == GameLibrary.Enumerations.LightTarget.Leader;

    public object SetLightSwitch
    {
        get => AsSetLight?.Switch ?? GameLibrary.Enumerations.LightSwitch.TurnOn;
        set
        {
            if (AsSetLight is null || value is not GameLibrary.Enumerations.LightSwitch change) return;
            AsSetLight.Switch = change;
            OnPropertyChanged();
        }
    }

    public object SetLightLanternKind
    {
        get => AsSetLight?.LanternKind ?? GameLibrary.Enumerations.LightKind.Lamp;
        set
        {
            if (AsSetLight is null || value is not GameLibrary.Enumerations.LightKind kind) return;
            AsSetLight.LanternKind = kind;
            OnPropertyChanged();
        }
    }

    public Windows.UI.Color SetLightPickerColor
    {
        get => (AsSetLight?.Color).ToColorOr(Microsoft.UI.Colors.Orange);
        set
        {
            if (AsSetLight is null || value == SetLightPickerColor) return;
            AsSetLight.Color = value.ToHex();
            OnPropertyChanged();
        }
    }

    // the names Set Light can pick on its map (the page's own unless another is picked): named lights, and the names of
    // placed props that carry lights
    public string[] SetLightNames
    {
        get
        {
            var map = AsSetLight?.MapId is { } id ? GameMaps.FirstOrDefault(x => x.Guid == id) : homeMap;
            if (map is null) return [];
            var lights = map.Lights.Select(x => x.Name);
            var props = map.Props.Where(x => gameDataService.Props.FirstOrDefault(p => p.Guid == x.PropGuid)?.Lights.Count > 0).Select(x => x.Name);
            return [.. lights.Concat(props).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Order()];
        }
    }

    public void ClearSetLightMap()
    {
        SetLightMapId = null;
        OnPropertyChanged(nameof(SetLightMapId));
    }

    // the map whose lights Set Light changes, none is the map the page runs on
    public Guid? SetLightMapId
    {
        get => AsSetLight?.MapId;
        set
        {
            if (AsSetLight is null) return;
            AsSetLight.MapId = value;
            AsSetLight.MapName = GameMaps.FirstOrDefault(x => x.Guid == value)?.Name;
            OnPropertyChanged(nameof(SetLightNames));
        }
    }

    // the names given to props that hold water on the map Set Prop Water changes (the page's own map unless another is picked)
    public string[] PropWaterNames
    {
        get
        {
            var map = AsPropWater?.MapId is { } id ? GameMaps.FirstOrDefault(x => x.Guid == id) : homeMap;
            if (map is null) return [];
            return
            [
                .. map.Props
                    .Where(x => !string.IsNullOrWhiteSpace(x.Name) && gameDataService.Props.FirstOrDefault(p => p.Guid == x.PropGuid)?.Water == GameLibrary.Enumerations.PropWater.HoldsWater)
                    .Select(x => x.Name!.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Order()
            ];
        }
    }

    public void ClearPropWaterMap()
    {
        PropWaterMapId = null;
        OnPropertyChanged(nameof(PropWaterMapId));
    }

    // the map whose props Set Prop Water changes, none is the map the page runs on
    public Guid? PropWaterMapId
    {
        get => AsPropWater?.MapId;
        set
        {
            if (AsPropWater is null) return;
            AsPropWater.MapId = value;
            AsPropWater.MapName = GameMaps.FirstOrDefault(x => x.Guid == value)?.Name;
            OnPropertyChanged(nameof(PropWaterNames));
        }
    }

    // how full, shown in percent
    public double PropWaterFillPercent
    {
        get => (AsPropWater?.Fill ?? 1) * 100;
        set
        {
            if (AsPropWater is null || double.IsNaN(value)) return;
            AsPropWater.Fill = Math.Clamp(value / 100, 0, 1);
            OnPropertyChanged();
        }
    }

    // the bodies of water on the map Set Water Level changes (the page's own map unless another is picked)
    public string[] WaterBodies
    {
        get
        {
            var map = AsWaterLevel?.MapId is { } id ? GameMaps.FirstOrDefault(x => x.Guid == id) : homeMap;
            return map is null ? [] : [.. WaterBuilder.Bodies(map).Select(x => x.Body)];
        }
    }

    public void ClearWaterLevelMap()
    {
        WaterLevelMapId = null;
        OnPropertyChanged(nameof(WaterLevelMapId));
    }

    // the map whose water Set Water Level changes, none is the map the page runs on
    public Guid? WaterLevelMapId
    {
        get => AsWaterLevel?.MapId;
        set
        {
            if (AsWaterLevel is null) return;
            AsWaterLevel.MapId = value;
            AsWaterLevel.MapName = GameMaps.FirstOrDefault(x => x.Guid == value)?.Name;
            OnPropertyChanged(nameof(WaterBodies));
        }
    }

    #endregion

    #region Synced selections

    public Guid? ActorAttributeActorId
    {
        get => AsActorAttribute?.ActorId;
        set
        {
            if (AsActorAttribute is null) return;
            AsActorAttribute.ActorId = value;
            AsActorAttribute.ActorName = Actors.FirstOrDefault(x => x.Guid == value)?.Name;
        }
    }

    public Guid? ActorAttributeAttributeId
    {
        get => AsActorAttribute?.AttributeId;
        set
        {
            if (AsActorAttribute is null) return;
            AsActorAttribute.AttributeId = value;
            AsActorAttribute.AttributeName = Attributes.FirstOrDefault(x => x.Guid == value)?.Name;
        }
    }

    public Guid? ActorArteActorId
    {
        get => AsActorArte?.ActorId;
        set
        {
            if (AsActorArte is null) return;
            AsActorArte.ActorId = value;
            AsActorArte.ActorName = Actors.FirstOrDefault(x => x.Guid == value)?.Name;
        }
    }

    public Guid? ActorArteArteId
    {
        get => AsActorArte?.ArteId;
        set
        {
            if (AsActorArte is null) return;
            AsActorArte.ArteId = value;
            AsActorArte.ArteName = Artes.FirstOrDefault(x => x.Guid == value)?.Name;
        }
    }

    public Guid? ChangeItemItemId
    {
        get => AsChangeItem?.ItemId;
        set
        {
            if (AsChangeItem is null) return;
            AsChangeItem.ItemId = value;
            AsChangeItem.ItemName = CarriedItems.FirstOrDefault(x => x.Guid == value)?.Name;
        }
    }

    public Guid? ActorDescriptionActorId
    {
        get => AsActorDescription?.ActorId;
        set
        {
            if (AsActorDescription is null) return;
            AsActorDescription.ActorId = value;
            AsActorDescription.ActorName = Actors.FirstOrDefault(x => x.Guid == value)?.Name;
        }
    }

    public Guid? ActorLifeActorId
    {
        get => AsActorLife?.ActorId;
        set
        {
            if (AsActorLife is null) return;
            AsActorLife.ActorId = value;
            AsActorLife.ActorName = Actors.FirstOrDefault(x => x.Guid == value)?.Name;
        }
    }

    public Guid? ActorManaActorId
    {
        get => AsActorMana?.ActorId;
        set
        {
            if (AsActorMana is null) return;
            AsActorMana.ActorId = value;
            AsActorMana.ActorName = Actors.FirstOrDefault(x => x.Guid == value)?.Name;
        }
    }

    public Guid? ActorExperienceActorId
    {
        get => AsActorExperience?.ActorId;
        set
        {
            if (AsActorExperience is null) return;
            AsActorExperience.ActorId = value;
            AsActorExperience.ActorName = Actors.FirstOrDefault(x => x.Guid == value)?.Name;
        }
    }

    public Guid? ActorLevelActorId
    {
        get => AsActorLevel?.ActorId;
        set
        {
            if (AsActorLevel is null) return;
            AsActorLevel.ActorId = value;
            AsActorLevel.ActorName = Actors.FirstOrDefault(x => x.Guid == value)?.Name;
        }
    }

    public Guid? ActorEquipmentActorId
    {
        get => AsActorEquipment?.ActorId;
        set
        {
            if (AsActorEquipment is null) return;
            AsActorEquipment.ActorId = value;
            AsActorEquipment.ActorName = Actors.FirstOrDefault(x => x.Guid == value)?.Name;
        }
    }

    public Guid? ActorEquipmentEquipmentId
    {
        get => AsActorEquipment?.EquipmentId;
        set
        {
            if (AsActorEquipment is null) return;
            AsActorEquipment.EquipmentId = value;
            AsActorEquipment.EquipmentName = Equipment.FirstOrDefault(x => x.Guid == value)?.Name;
        }
    }

    public Guid? ActorImageActorId
    {
        get => AsActorImage?.ActorId;
        set
        {
            if (AsActorImage is null) return;
            AsActorImage.ActorId = value;
            AsActorImage.ActorName = Actors.FirstOrDefault(x => x.Guid == value)?.Name;
        }
    }

    public Guid? ActorStateActorId
    {
        get => AsActorState?.ActorId;
        set
        {
            if (AsActorState is null) return;
            AsActorState.ActorId = value;
            AsActorState.ActorName = Actors.FirstOrDefault(x => x.Guid == value)?.Name;
        }
    }

    public Guid? ActorStateStateId
    {
        get => AsActorState?.StateId;
        set
        {
            if (AsActorState is null) return;
            AsActorState.StateId = value;
            AsActorState.StateName = States.FirstOrDefault(x => x.Guid == value)?.Name;
        }
    }

    public Guid? EntityAnimationAnimationId
    {
        get => AsEntityAnimation?.AnimationId;
        set
        {
            if (AsEntityAnimation is null) return;
            AsEntityAnimation.AnimationId = value;
            AsEntityAnimation.AnimationName = Animations.FirstOrDefault(x => x.Guid == value)?.Name;
        }
    }

    // the entity commands (balloon, erase, opacity, transfer, animation, state): this entity, the player or another
    // entity on the map
    public TargetChoice[] EntityTargets { get; } = TargetChoice.List(mapEntities ?? []);

    public TargetChoice? EntityTarget
    {
        get => Action is IEntityTargetAction target ? TargetChoice.Find(EntityTargets, target.TargetsPlayer, target.EntityId) : null;
        set
        {
            if (value is null || value == EntityTarget || Action is not IEntityTargetAction target) return;
            target.TargetsPlayer = value.Player;
            target.EntityId = value.Id;
            target.TargetName = value.Id is null ? null : value.Name;
            OnPropertyChanged();
        }
    }

    // a self switch belongs to this entity or another entity on the map (the player has none), saved as its id on the map
    public TargetChoice[] SwitchTargets => field ??= [EntityTargets[0], .. EntityTargets[2..]];

    public TargetChoice? SelfSwitchTarget
    {
        get => AsFlow is { } flow ? SwitchTargets.FirstOrDefault(x => x.MapId is not null && x.MapId == flow.SelfSwitchEntity) ?? SwitchTargets[0] : null;
        set
        {
            if (value is null || value == SelfSwitchTarget || AsFlow is not { } flow) return;

            flow.SelfSwitchEntity = value.MapId;
            OnPropertyChanged();
        }
    }

    // scroll map: a tile (the X and Y), the player or an entity on the map
    public TargetChoice[] ScrollTargets => field ??= [new TargetChoice(null, false, "Tile"), .. EntityTargets[1..]];

    public TargetChoice? ScrollTarget
    {
        get => AsScrollMap is { } scroll ? TargetChoice.Find(ScrollTargets, scroll.TargetPlayer, scroll.TargetEntityId) : null;
        set
        {
            if (value is null || value == ScrollTarget || AsScrollMap is not { } scroll) return;
            scroll.TargetPlayer = value.Player;
            scroll.TargetEntityId = value.Id;
            OnPropertyChanged();
        }
    }

    // play media: the media folder decides how it plays
    public string[] MediaFolders { get; } = ["BGM", "BGS", "ME", "SFX"];

    public string? MediaFolder
    {
        get => AsPlayMedia?.Path;
        set
        {
            if (AsPlayMedia is not { } media || value == media.Path) return;
            media.Path = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(MediaFiles));

            // a name from the old folder isn't in the new one
            if (media.MediaName is { } name && !MediaFiles.Contains(name)) media.MediaName = null;
            OnPropertyChanged(nameof(MediaFile));
        }
    }

    // the files in the picked folder, "(None)" first
    public string[] MediaFiles =>
        mediaDirectory is null || AsPlayMedia?.Path is not { Length: > 0 } folder
            ? [AudioFiles.None]
            : [AudioFiles.None, .. AudioFiles.InFolder(Path.Combine(mediaDirectory, folder))];

    public string? MediaFile
    {
        get => AsPlayMedia is { } media ? media.MediaName ?? AudioFiles.None : null;
        set
        {
            if (value is null || AsPlayMedia is not { } media) return;
            var name = value == AudioFiles.None ? null : value;
            if (name == media.MediaName) return;
            media.MediaName = name;
            OnPropertyChanged();
        }
    }

    // the balloons from the Balloon Icons settings, None first
    public NamedChoice[] BalloonChoices { get; } = NamedChoice.List("None", gameDataService.BalloonIcons.AsEnumerable().OrderBy(x => x.Id));

    public NamedChoice? BalloonIcon
    {
        get => AsEntityBalloonIcon is { } balloon ? NamedChoice.Find(BalloonChoices, balloon.BalloonIconId) : null;
        set
        {
            if (value is null || value == BalloonIcon || AsEntityBalloonIcon is not { } balloon) return;
            balloon.BalloonIconId = value.Id;
            balloon.BalloonIconName = value.Id is null ? null : value.Name;
            OnPropertyChanged();
        }
    }

    public Guid? EntityStateStateId
    {
        get => AsEntityState?.StateId;
        set
        {
            if (AsEntityState is null) return;
            AsEntityState.StateId = value;
            AsEntityState.StateName = States.FirstOrDefault(x => x.Guid == value)?.Name;
        }
    }

    public Guid? EntityTransferMapId
    {
        get => AsEntityTransfer?.MapId;
        set
        {
            if (AsEntityTransfer is null) return;
            AsEntityTransfer.MapId = value;
            AsEntityTransfer.MapName = GameMaps.FirstOrDefault(x => x.Guid == value)?.Name;
            TransferSpot?.Reload();
        }
    }

    public Guid? PartyActorId
    {
        get => AsParty?.ActorId;
        set
        {
            if (AsParty is null) return;
            AsParty.ActorId = value;
            AsParty.ActorName = Actors.FirstOrDefault(x => x.Guid == value)?.Name;
        }
    }

    // Change Influence and Set Influence keep the actor's name for the page list
    public Guid? InfluenceActorId
    {
        get => AsChangeInfluence?.ActorId ?? AsSetInfluence?.ActorId;
        set
        {
            var name = Actors.FirstOrDefault(x => x.Guid == value)?.Name;
            if (AsChangeInfluence is { } change)
            {
                change.ActorId = value;
                change.ActorName = name;
            }

            if (AsSetInfluence is { } set)
            {
                set.ActorId = value;
                set.ActorName = name;
            }
        }
    }

    // Talk keeps the actor's name for the page list
    public Guid? TalkActorId
    {
        get => AsTalk?.ActorId;
        set
        {
            if (AsTalk is null) return;
            AsTalk.ActorId = value;
            AsTalk.ActorName = Actors.FirstOrDefault(x => x.Guid == value)?.Name;
        }
    }

    public Guid? RecoverActorId
    {
        get => AsRecover?.ActorId;
        set
        {
            if (AsRecover is null) return;
            AsRecover.ActorId = value;
            AsRecover.ActorName = Actors.FirstOrDefault(x => x.Guid == value)?.Name;
        }
    }

    public Guid? InitiateBattleTroopId
    {
        get => AsInitiateBattle?.TroopId;
        set
        {
            if (AsInitiateBattle is null) return;
            AsInitiateBattle.TroopId = value;
            AsInitiateBattle.TroopName = Troops.FirstOrDefault(x => x.Guid == value)?.Name;
        }
    }

    // a random battle shows the troop list to tick instead of the one troop
    public bool InitiateBattleRandom
    {
        get => AsInitiateBattle?.RandomTroop ?? false;
        set
        {
            if (AsInitiateBattle is null || AsInitiateBattle.RandomTroop == value) return;
            AsInitiateBattle.RandomTroop = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(InitiateBattleSingle));
        }
    }

    public bool InitiateBattleSingle => !InitiateBattleRandom;

    // Play Conversation: one conversation by Key, or the first of a list whose conditions pass
    public bool PlayConversationFirstMatching
    {
        get => AsPlayConversation?.FirstMatching ?? false;
        set
        {
            if (AsPlayConversation is null || AsPlayConversation.FirstMatching == value) return;
            AsPlayConversation.FirstMatching = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(PlayConversationSingle));
        }
    }

    public bool PlayConversationSingle => !PlayConversationFirstMatching;

    public bool HasNoConversations => Conversations.Count == 0;

    // the First Matching list, tried top to bottom
    public ObservableCollection<ConversationPick> PlayConversationPicks => field ??= AsPlayConversation is { } play
        ? [.. play.Keys.Select(x => new ConversationPick(Conversations, x, SyncConversationKeys, RemoveConversationPick))]
        : [];

    public RelayCommand AddConversationPickCommand => field ??= new RelayCommand(() =>
    {
        PlayConversationPicks.Add(new ConversationPick(Conversations, null, SyncConversationKeys, RemoveConversationPick));
        SyncConversationKeys();
    });

    public TroopChoice[] InitiateBattleTroopChoices => field ??= AsInitiateBattle is { } battle
        ? [.. Troops.Select(x => new TroopChoice(x, battle.RandomTroopIds))]
        : [];

    public Guid? SaveAnimationId
    {
        get => AsSave?.AnimationId;
        set
        {
            if (AsSave is null) return;
            AsSave.AnimationId = value;
            AsSave.AnimationName = Animations.FirstOrDefault(x => x.Guid == value)?.Name;
        }
    }

    #endregion

    #region Private Methods

    private void RemoveConversationPick(ConversationPick pick)
    {
        PlayConversationPicks.Remove(pick);
        SyncConversationKeys();
    }

    // the rows back onto the action, leaving out rows with nothing picked yet
    private void SyncConversationKeys()
    {
        if (AsPlayConversation is not { } play) return;
        play.Keys.Clear();
        play.Keys.AddRange(PlayConversationPicks.Select(x => x.Key).OfType<string>().Where(x => x.Length > 0));
    }

    // only a transfer gets the map preview, loaded straight away so it's drawn when the popup opens
    private static MapSpotPreview? CreateTransferSpot(PageAction action, IGameDataService gameDataService, IGraphicsService? graphicsService, string? graphicsDirectory, GameMap? homeMap)
    {
        if (action is not EntityTransferAction transfer || graphicsService is null || graphicsDirectory is null) return null;

        var preview = new MapSpotPreview(transfer, gameDataService, graphicsService, graphicsDirectory, homeMap);
        preview.Reload();
        return preview;
    }

    #endregion
}
