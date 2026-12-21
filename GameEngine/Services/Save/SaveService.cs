using GameEngine.Models;
using GameEngine.Models.Battle;
using GameEngine.Models.Save;
using GameEngine.Services.GameState;
using GameEngine.Services.Party;
using GameLibrary.Enumerations;
using GameLibrary.Models.Modules;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Json;
using GameLibrary.Services.Location;
using GameLibrary.Utilities.Collections;

namespace GameEngine.Services.Save;

/// <summary>
/// Saving and loading games. Each slot is one file (Slot1.save, Slot2.save ...) in Documents\Mercury Game Maker\Saves\
/// &lt;game folder&gt;, holding the whole game state (SaveFile). A save is written next to the old one and swapped in, so a
/// slot is always either the old save or the new one. Loading puts the state back; the caller then loads the saved map
/// with the player at the saved spot.
/// </summary>
public class SaveService(
    IGameDataService gameDataService,
    IGameStateService gameStateService,
    ILocationService locationService,
    IJsonService jsonService,
    PartyService partyService)
{
    #region Constants

    private const string Extension = ".save";

    #endregion

    #region Properties

    public int SlotCount => Math.Max(1, gameDataService.GameSettings.SaveSlots);

    private string Directory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        "Mercury Game Maker",
        "Saves",
        Path.GetFileName(Path.TrimEndingDirectorySeparator(locationService.GameDirectory ?? "Game")));

    #endregion

    #region Methods

    /// <summary>Whether any slot holds a save, for the title screen's Continue.</summary>
    public bool HasAnySave() => Enumerable.Range(1, SlotCount).Any(x => File.Exists(SlotPath(x)));

    /// <summary>The save in a slot (counting from 1), or null when it's empty or can't be read.</summary>
    public SaveFile? Read(int slot)
    {
        var path = SlotPath(slot);
        if (!File.Exists(path)) return null;

        try
        {
            return jsonService.DecryptFile<SaveFile>(path);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Writes the game as it is now into a slot. Called from the game loop while the map stands still.</summary>
    public void Write(int slot)
    {
        var file = Capture();
        var path = SlotPath(slot);
        var temp = path + ".saving";
        System.IO.Directory.CreateDirectory(Directory);
        File.WriteAllText(temp, jsonService.Serialize(file));
        File.Move(temp, path, true);
    }

    /// <summary>Puts a save's state back in place of the game's. The caller loads the map afterwards.</summary>
    public void Restore(SaveFile file)
    {
        gameStateService.PlayTime = file.PlayTime;

        gameStateService.ActiveParty.Clear();
        gameStateService.ActiveParty.AddRange(file.ActiveParty);
        gameStateService.OwnedParty.Clear();
        gameStateService.OwnedParty.UnionWith(file.OwnedParty);
        gameStateService.Actors.Clear();
        foreach (var actor in file.Actors) gameStateService.Actors[actor.Guid] = actor;

        gameStateService.CarriedStates.Clear();
        foreach (var saved in file.CarriedStates)
        {
            // a state removed from the game data since the save is left out
            if (gameDataService.States.ById(saved.State) is not { } state) continue;
            CarriedState carried = new(state, saved.Level, saved.Power, saved.Accuracy, saved.Critical, saved.SourceActor)
            {
                Stacks = saved.Stacks,
                Left = saved.Left,
                NextTick = saved.NextTick
            };

            if (!gameStateService.CarriedStates.TryGetValue(saved.Actor, out var list)) gameStateService.CarriedStates[saved.Actor] = list = [];
            list.Add(carried);
        }

        Replace(gameStateService.Items, file.Items);
        gameStateService.Money = file.Money;
        Replace(gameStateService.Switches, file.Switches);
        Replace(gameStateService.Variables, file.Variables);

        gameStateService.SelfSwitches.Clear();
        foreach (var x in file.SelfSwitches) gameStateService.SelfSwitches[(x.Map, x.Entity, x.Key)] = x.Value;

        gameStateService.EntityPlaces.Clear();
        // kept unscaled in the file: the scale follows the screen, which may not be the one the game was saved on
        var scale = Scale;
        foreach (var x in file.EntityPlaces) gameStateService.EntityPlaces[(x.Map, x.Entity)] = new EntityPlace(x.X * scale, x.Y * scale, x.Z, x.SortZ, x.Direction);

        gameStateService.DepartedEntities.Clear();
        foreach (var x in file.DepartedEntities) gameStateService.DepartedEntities.Add((x.Map, x.Entity));

        gameStateService.VisitingEntities.Clear();
        foreach (var x in file.VisitingEntities)
        {
            if (!gameStateService.VisitingEntities.TryGetValue(x.Map, out var list)) gameStateService.VisitingEntities[x.Map] = list = [];
            list.Add(new VisitingEntity(x.Entity, x.X, x.Y, x.Direction));
        }

        gameStateService.Weather = file.Weather;
        gameStateService.Clock = file.Clock;
        gameStateService.ClockStopped = file.ClockStopped;
        gameStateService.InspectedEnemies.Clear();
        gameStateService.InspectedEnemies.UnionWith(file.InspectedEnemies);
        gameStateService.SeenConversations.Clear();
        gameStateService.SeenConversations.UnionWith(file.SeenConversations);
        gameStateService.TalkLog.Clear();
        gameStateService.TalkLog.AddRange(file.TalkLog);
        Replace(gameStateService.Influence, file.Influence);
        gameStateService.LocationTagsAdded.Clear();
        gameStateService.LocationTagsAdded.UnionWith(file.LocationTagsAdded);
        Replace(gameStateService.TalkPacing, file.TalkPacing);
        gameStateService.SkitCooldown = file.SkitCooldown;
        Replace(gameStateService.WaterLevels, file.WaterLevels);
        Replace(gameStateService.PropWaterFills, file.PropWaterFills ?? []);
        Replace(gameStateService.LightStates, file.LightStates ?? []);
        gameStateService.LeaderLight = file.LeaderLight;
    }

    #endregion

    #region Private Methods

    private double Scale => gameDataService.ScaleFactor <= 0 ? 1 : gameDataService.ScaleFactor;

    private string SlotPath(int slot) => Path.Combine(Directory, $"Slot{slot}{Extension}");

    // the game as it is now. The current map's entities are remembered the way leaving the map does it, so they're
    // back where they stood when the save loads
    private SaveFile Capture()
    {
        var scale = Scale;
        var map = gameStateService.ActiveMap;
        var leader = partyService.Leader;
        var position = gameStateService.Player?.GetModule<PositionModule>();

        Dictionary<(Guid Map, Guid Entity), EntityPlace> places = new(gameStateService.EntityPlaces);
        if (map is not null)
        {
            foreach (var entity in gameStateService.MapEntities.Where(x => x != gameStateService.Player))
            {
                var key = (map.Guid, entity.Entity.Guid);
                if (entity is { IsErased: false, ActivePage.RemembersPosition: true } && entity.GetModule<PositionModule>() is { } at)
                {
                    places[key] = new EntityPlace(at.X, at.Y, at.Z, at.SortZ, at.Direction);
                }
                else places.Remove(key);
            }
        }

        return new SaveFile
        {
            SavedAt = DateTime.Now,
            PlayTime = gameStateService.PlayTime,
            LeaderName = leader?.Name ?? string.Empty,
            LeaderLevel = leader?.Level ?? 0,
            MapName = map?.Name ?? string.Empty,

            MapGuid = map?.Guid ?? Guid.Empty,
            PlayerX = (position?.X ?? 0) / scale,
            PlayerY = (position?.Y ?? 0) / scale,
            PlayerDirection = position is null || position.Direction == Direction.None ? Direction.Down : (Direction) ((int) position.Direction % 4),

            ActiveParty = [.. gameStateService.ActiveParty],
            OwnedParty = [.. gameStateService.OwnedParty],
            Actors = [.. gameStateService.Actors.Values.Select(x => jsonService.Copy(x)!)],
            CarriedStates =
            [
                .. gameStateService.CarriedStates.SelectMany(pair => pair.Value.Select(x => new SavedCarriedState(
                    pair.Key, x.State.Guid, x.Level, x.Power, x.Accuracy, x.Critical, x.SourceActor, x.Stacks, x.Left, x.NextTick)))
            ],
            Items = new Dictionary<Guid, int>(gameStateService.Items),
            Money = gameStateService.Money,

            Switches = new Dictionary<string, bool>(gameStateService.Switches),
            Variables = new Dictionary<string, string>(gameStateService.Variables),
            SelfSwitches = [.. gameStateService.SelfSwitches.Select(x => new SavedSelfSwitch(x.Key.Map, x.Key.Entity, x.Key.Key, x.Value))],
            EntityPlaces = [.. places.Select(x => new SavedPlace(x.Key.Map, x.Key.Entity, x.Value.X / scale, x.Value.Y / scale, x.Value.Z, x.Value.SortZ, x.Value.Direction))],
            DepartedEntities = [.. gameStateService.DepartedEntities.Select(x => new SavedEntityKey(x.Map, x.Entity))],
            VisitingEntities =
            [
                .. gameStateService.VisitingEntities.SelectMany(pair => pair.Value.Select(x => new SavedVisitor(pair.Key, x.Entity, x.X, x.Y, x.Direction)))
            ],
            Weather = gameStateService.Weather,
            Clock = gameStateService.Clock,
            ClockStopped = gameStateService.ClockStopped,
            InspectedEnemies = [.. gameStateService.InspectedEnemies],
            SeenConversations = [.. gameStateService.SeenConversations],
            TalkLog = [.. gameStateService.TalkLog],
            Influence = new Dictionary<Guid, int>(gameStateService.Influence),
            LocationTagsAdded = [.. gameStateService.LocationTagsAdded],
            TalkPacing = new Dictionary<Guid, string>(gameStateService.TalkPacing),
            SkitCooldown = gameStateService.SkitCooldown,
            WaterLevels = new Dictionary<string, double>(gameStateService.WaterLevels),
            PropWaterFills = new Dictionary<string, double>(gameStateService.PropWaterFills),
            LightStates = gameStateService.LightStates.ToDictionary(x => x.Key, x => new LightState { IsOn = x.Value.IsOn, Color = x.Value.Color }),
            LeaderLight = gameStateService.LeaderLight
        };
    }

    private static void Replace<TKey, TValue>(Dictionary<TKey, TValue> target, Dictionary<TKey, TValue> source) where TKey : notnull
    {
        target.Clear();
        foreach (var (key, value) in source) target[key] = value;
    }

    #endregion
}
