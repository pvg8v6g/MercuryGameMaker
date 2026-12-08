using System.Collections.ObjectModel;
using GameLibrary.Models;
using GameLibrary.Models.GameData;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Json;
using GameLibrary.Services.Location;
using GameLibrary.Tasks;
using GameLibrary.Utilities.ComponentModels;
using GameMaker.Services.Dialogue;
using GameMaker.Services.Maps;

namespace GameMaker.Tasks;

public class LoadDataTask(
    ILocationService locationService,
    IJsonService jsonService,
    IGameDataService gameDataService,
    IDialogueRenameService dialogueRenameService) : EngineTask
{
    public override Task Call()
    {
        GatherWorkload();
        LoadData();

        // the names as loaded, so a rename before the next save can be found in the dialogue
        dialogueRenameService.Remember();
        Work = MaxWork;
        return Task.CompletedTask;
    }

    private void GatherWorkload()
    {
        MaxWork += Directory.GetFiles(Path.Combine(locationService.GameDirectory!, "Settings", "Attributes")).Length; // attributes
        MaxWork += Directory.GetFiles(Path.Combine(locationService.GameDirectory!, "Settings", "Elements")).Length; // elements
        MaxWork += Directory.GetFiles(Path.Combine(locationService.GameDirectory!, "Settings", "Growths")).Length; // growths
        MaxWork += Directory.GetFiles(Path.Combine(locationService.GameDirectory!, "Settings", "BalloonIcons")).Length; // balloon icons
        MaxWork += Directory.GetFiles(Path.Combine(locationService.GameDirectory!, "Fighters", "Actors")).Length; // actors
        MaxWork += Directory.GetFiles(Path.Combine(locationService.GameDirectory!, "Disciplines")).Length; // disciplines
        MaxWork += Directory.GetFiles(Path.Combine(locationService.GameDirectory!, "Artes")).Length; // artes
        MaxWork += Directory.GetFiles(Path.Combine(locationService.GameDirectory!, "Items", "Consumables")).Length; // consumables
        MaxWork += Directory.GetFiles(Path.Combine(locationService.GameDirectory!, "Items", "Equipment")).Length; // equipment
        MaxWork += Directory.GetFiles(Path.Combine(locationService.GameDirectory!, "Fighters", "Enemies")).Length; // enemies
        MaxWork += Directory.GetFiles(Path.Combine(locationService.GameDirectory!, "Troops")).Length; // troops
        MaxWork += Directory.GetFiles(Path.Combine(locationService.GameDirectory!, "States")).Length; // states
        MaxWork += Directory.GetFiles(Path.Combine(locationService.GameDirectory!, "Animations")).Length; // animations
        MaxWork += Directory.GetFiles(Path.Combine(locationService.GameDirectory!, "Maps")).Length; // maps
        MaxWork += Directory.GetFiles(Path.Combine(locationService.GameDirectory!, "Props")).Length; // props
        MaxWork += Directory.GetFiles(Path.Combine(locationService.GameDirectory!, "FillSets")).Length; // fill sets
        var common = Path.Combine(locationService.GameDirectory!, "CommonEntities");
        if (Directory.Exists(common)) MaxWork += Directory.GetFiles(common).Length; // common entities (a game may not have any yet)
        var conversations = Path.Combine(locationService.GameDirectory!, "Conversations");
        if (Directory.Exists(conversations)) MaxWork += Directory.GetFiles(conversations).Length; // conversations
    }

    private void LoadData()
    {
        DecryptData(Path.Combine("Settings", "Attributes"), gameDataService.Attributes);
        DecryptData(Path.Combine("Settings", "Elements"), gameDataService.Elements);
        DecryptData(Path.Combine("Settings", "Growths"), gameDataService.Growths);
        DecryptData(Path.Combine("Settings", "BalloonIcons"), gameDataService.BalloonIcons);
        DecryptData(Path.Combine("Fighters", "Actors"), gameDataService.Actors);
        DecryptData(Path.Combine("Disciplines"), gameDataService.Disciplines);
        DecryptData(Path.Combine("Artes"), gameDataService.Artes);
        DecryptData(Path.Combine("Items", "Consumables"), gameDataService.Consumables);
        DecryptData(Path.Combine("Items", "Ingredients"), gameDataService.Ingredients);
        DecryptData(Path.Combine("Items", "Materials"), gameDataService.Materials);
        DecryptData(Path.Combine("Items", "Equipment"), gameDataService.Equipment);
        DecryptData(Path.Combine("Fighters", "Enemies"), gameDataService.Enemies);
        DecryptData(Path.Combine("Troops"), gameDataService.Troops);
        DecryptData(Path.Combine("States"), gameDataService.States);
        DecryptData(Path.Combine("Animations"), gameDataService.Animations);
        DecryptData(Path.Combine("Maps"), gameDataService.GameMaps);
        DecryptData(Path.Combine("Props"), gameDataService.Props);
        DecryptData(Path.Combine("FillSets"), gameDataService.FillSets);
        DecryptData(Path.Combine("CommonEntities"), gameDataService.CommonEntities);
        SeedCommonEntities();
        DecryptData(Path.Combine("Conversations"), gameDataService.Conversations);

        var gameStart = Path.Combine(locationService.GameDirectory!, "Settings", "GameStart.data");
        if (File.Exists(gameStart) && jsonService.DecryptFile<GameStart>(gameStart) is { } start) gameDataService.GameStart = start;

        var gameSettings = Path.Combine(locationService.GameDirectory!, "Settings", "GameSettings.data");
        gameDataService.GameSettings = File.Exists(gameSettings) && jsonService.DecryptFile<GameSettings>(gameSettings) is { } settings ? settings : new GameSettings();

        var relationships = Path.Combine(locationService.GameDirectory!, "Settings", "Relationships.data");
        gameDataService.Relationships = File.Exists(relationships) && jsonService.DecryptFile<GameLibrary.Models.Relationships.RelationshipSettings>(relationships) is { } loaded
            ? loaded
            : new GameLibrary.Models.Relationships.RelationshipSettings();

        var skits = Path.Combine(locationService.GameDirectory!, "Settings", "Skits.data");
        gameDataService.Skits = File.Exists(skits) && jsonService.DecryptFile<GameLibrary.Models.Skits.SkitSettings>(skits) is { } skitSettings
            ? skitSettings
            : new GameLibrary.Models.Skits.SkitSettings();
    }

    // a game with no common entities starts with the built-in door, stairs and chest as saved ones, so they can be
    // changed on the Common Entities page like any other
    private void SeedCommonEntities()
    {
        if (gameDataService.CommonEntities.Count > 0) return;

        var id = 1;
        foreach (var entity in CommonEntityTemplates.BuiltIn())
        {
            entity.Id = id++;
            gameDataService.CommonEntities.Add(entity);
        }
    }

    private void DecryptData<T>(string path, ObservableCollection<T> collection) where T : BaseModel
    {
        var directoryPath = Path.Combine(locationService.GameDirectory!, path);
        // a folder a game doesn't have yet (an older game without ingredients, say) just has nothing in it
        if (!Directory.Exists(directoryPath)) return;
        foreach (var entityFile in Directory.GetFiles(directoryPath))
        {
            if (!entityFile.EndsWith(".data")) continue;
            var entity = jsonService.DecryptData<T>(entityFile);
            if (entity is null)
            {
                Work++;
                continue;
            }

            collection.Add(entity);
            Work++;
        }

        collection.OrderBy(x => x.Id).Apply();
    }
}
