using GameLibrary.Models.Media;
using GameLibrary.Models.Props;
using System.Collections.ObjectModel;
using GameLibrary.Models.Animations;
using GameLibrary.Models.Artes;
using GameLibrary.Models.Balloons;
using GameLibrary.Models.Disciplines;
using GameLibrary.Models.Fighter;
using GameLibrary.Models.GameData;
using GameLibrary.Models.GameMaps;
using GameLibrary.Models.Growths;
using GameLibrary.Models.Items;
using GameLibrary.Models.States;
using GameLibrary.Models.Troops;
using MercuryLibrary.WinUI3Components;
using Attribute = GameLibrary.Models.Attributes.Attribute;

namespace GameLibrary.Services.GameData;

public partial class GameDataService : PropertyChangedUpdater, IGameDataService
{
    #region Properties

    public double WindowWidth
    {
        get;
        set => SetField(ref field, value);
    } = 0.0d;

    public double WindowHeight
    {
        get;
        set => SetField(ref field, value);
    } = 0.0d;

    public double ScreenWidth
    {
        get;
        set => SetField(ref field, value);
    } = 0.0d;

    public double ScreenHeight
    {
        get;
        set => SetField(ref field, value);
    } = 0.0d;

    public double GameWidth { get; set; } = 0.0d;

    public double GameHeight { get; set; } = 0.0d;

    public double ScaleFactor { get; set; } = 1.0d;

    public int GridSize { get; set; } = 48;

    public int Division { get; set; } = 12;

    // how far a character moves in one step (one tap of a direction), in unscaled map pixels: the grid divided by Division.
    // Props snap to it in the editor, so nothing sits between two places a character can stand
    public int StepSize => Math.Max(1, GridSize / Math.Max(1, Division));

    public double FrameRate { get; set; } = 16.6666667d; // 60fps

    public int MaxEntities { get; set; } = 5000;

    public bool Paused { get; set; }

    public string[] GameGraphicsMapFolders { get; set; } = ["Parallax", "Light", "Ground", "Underlayment"];

    // the game's level cap, kept in GameSettings so it's saved with the game
    public int LevelCap
    {
        get => GameSettings.LevelCap;
        set => GameSettings.LevelCap = value;
    }

    public int ExperienceBase
    {
        get => GameSettings.ExperienceBase;
        set => GameSettings.ExperienceBase = value;
    }

    public double ExperienceExponent
    {
        get => GameSettings.ExperienceExponent;
        set => GameSettings.ExperienceExponent = value;
    }

    public int ExperienceForLevel(int level) => GameSettings.ExperienceForLevel(level);

    public Guid LifeAttributeGuid => new("0581680B-6BCC-4668-AA4A-FA2BCE8160DA");

    public Guid ManaAttributeGuid => new("22F0A795-4295-45AB-9EEC-909164E58E91");

    #endregion

    #region Game Objects

    public ObservableCollection<GameMap> GameMaps { get; } = [];

    public GameStart GameStart { get; set; } = new();

    public Models.Relationships.RelationshipSettings Relationships { get; set; } = new();

    public Models.Skits.SkitSettings Skits { get; set; } = new();

    public GameSettings GameSettings
    {
        get;
        set
        {
            field = value;

            // a loaded game's own defaults replace the last game's, even when its file doesn't mention them
            AudioDefaults.Volume = value.DefaultVolume;
            AudioDefaults.Pitch = value.DefaultPitch;
        }
    } = new();

    public ObservableCollection<Fighter> Actors { get; } = [];

    public ObservableCollection<Discipline> Disciplines { get; } = [];

    public ObservableCollection<Arte> Artes { get; } = [];

    public ObservableCollection<Consumable> Consumables { get; } = [];

    public ObservableCollection<Ingredient> Ingredients { get; } = [];

    public ObservableCollection<Material> Materials { get; } = [];

    public ObservableCollection<Equipment> Equipment { get; } = [];

    public ObservableCollection<Fighter> Enemies { get; } = [];

    public ObservableCollection<Troop> Troops { get; } = [];

    public ObservableCollection<State> States { get; } = [];

    public ObservableCollection<Animation> Animations { get; } = [];

    public ObservableCollection<Prop> Props { get; } = [];

    public ObservableCollection<FillSet> FillSets { get; } = [];

    // entities saved to make again on any map (a door, a chest), on top of the built-in ones
    public ObservableCollection<Models.Entity> CommonEntities { get; } = [];

    public ObservableCollection<Models.Conversations.Conversation> Conversations { get; } = [];

    public ObservableCollection<Attribute> Attributes { get; } = [];

    public ObservableCollection<Attribute> Elements { get; } = [];

    public ObservableCollection<Growth> Growths { get; } = [];

    public ObservableCollection<BalloonIcon> BalloonIcons { get; } = [];

    #endregion
}
