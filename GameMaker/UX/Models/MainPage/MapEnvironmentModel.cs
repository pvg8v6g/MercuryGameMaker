using GameLibrary.Models.GameMaps;

namespace GameMaker.UX.Models.MainPage;

/// <summary>
/// One of the shared environments (water, lava, fog). Turning it on adds it to the map's environments,
/// turning it off removes it along with its settings.
/// </summary>
public partial class MapEnvironmentModel(GameMap map, string name, string graphicsDirectory) : MapImageModel(FindOption(map, name))
{
    #region Properties

    public MapEnvironment Environment => (MapEnvironment) Settings;

    public override string Name => name;

    // the editor shows the first frame, the game animates them all
    public string[] FramePaths { get; } = new MapEnvironment(name).FramePaths(graphicsDirectory);

    // this map's mask for it (Graphics\Maps\Environment\Masks\map{Id}_{Name}.png), null when it covers the whole map
    public string? MaskPath { get; } = new MapEnvironment(name).MaskPath(graphicsDirectory, map.Id);

    public string ImageText => (FramePaths.Length == 1 ? "Still" : $"{FramePaths.Length} frames") + (MaskPath is null ? "" : ", masked");

    public string ToolTip => MaskPath is null
        ? $"Loaded from Graphics\\Maps\\Environment\\{name}, tiled over the whole map. A mask in Environment\\Masks\\map{map.Id}_{name}.png would keep it to part of the map."
        : $"Loaded from Graphics\\Maps\\Environment\\{name}, tiled over the map and shown only where this map's mask (Environment\\Masks\\map{map.Id}_{name}.png) is white.";

    // the unscaled size of one frame, the editor tiles it over the map
    public (double Width, double Height) FrameSize { get; set; }

    public bool IsOn
    {
        get => map.Environments.Contains(Environment);
        set
        {
            if (value == IsOn) return;
            if (value) map.Environments.Add(Environment);
            else map.Environments.Remove(Environment);
            OnPropertyChanged();
        }
    }

    #endregion

    #region Methods

    // the map's environment by this name, or a new one at the defaults
    private static MapEnvironment FindOption(GameMap map, string name)
    {
        if (map.Environments.FirstOrDefault(x => x.Name == name) is { } option) return option;

        var environment = new MapEnvironment(name);
        environment.Reset();
        return environment;
    }

    #endregion
}
