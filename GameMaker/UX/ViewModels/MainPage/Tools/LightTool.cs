using System.Collections.ObjectModel;
using System.ComponentModel;
using Windows.Foundation;
using GameLibrary.Enumerations;
using GameLibrary.Models.GameMaps;
using GameLibrary.Utilities;
using GameMaker.UX.Models.Lights;
using GameMaker.UX.Models.MainPage;
using MercuryLibrary.ImageComponents;
using MercuryLibrary.WinUI3Components;

namespace GameMaker.UX.ViewModels.MainPage.Tools;

/// <summary>
/// Lights mode: lights placed on the map, drawn from code just as the game draws them. Click empty ground to place a
/// light of the picked kind, click a light to pick it, drag it to move it, drag the picked light's ring to change its
/// reach. Double-click (or Edit) opens its settings, Delete removes it, arrows nudge it, Ctrl+C / Ctrl+V copy it.
/// </summary>
public partial class LightTool(MainPageViewModel editor) : PropertyChangedUpdater, IMapTool
{
    #region Constants

    // how close (map pixels) a press must be to a light's dot, or to the picked light's ring, to grab it
    private const double GrabDistance = 12;

    // a step of the arrow keys: a character step, or a whole tile with Shift
    private const int Step = 4;

    #endregion

    #region Fields

    // the PointLight drawing each placed light in the scene, made when the scene is built
    private readonly Dictionary<MapLight, PointLight> _points = [];

    private GameMap? _map;
    private MapLight? _drag;
    private bool _resizing;
    private Point _grabOffset;
    private MapLight? _copied;

    #endregion

    #region Properties

    public LightKind[] Kinds { get; } = Enum.GetValues<LightKind>();

    // the kind a click places
    public LightKind NewKind
    {
        get;
        set => SetField(ref field, value);
    } = LightKind.Torch;

    public LightModel? SelectedLight
    {
        get;
        private set
        {
            if (field == value) return;
            SetField(ref field, value);
            OnPropertyChanged(nameof(HasSelectedLight));
            editor.OnLightSelectionChanged();
            Redraw();
        }
    }

    public bool HasSelectedLight => SelectedLight is not null;

    // what the map draws over the lights: a dot, a ring at the reach and a name for each
    public ObservableCollection<LightMarker> Markers { get; } = [];

    public int SnapSize => editor.TileSize;

    public bool CanPaste => _copied is not null;

    #endregion

    #region Methods

    // the map's lights, watched so a change in the popup shows straight away
    public void Load(GameMap? map)
    {
        if (_map is not null)
        {
            _map.Lights.CollectionChanged -= OnLightsChanged;
            foreach (var light in _map.Lights) light.PropertyChanged -= OnLightChanged;
        }

        _map = map;
        SelectedLight = null;
        if (map is not null)
        {
            map.Lights.CollectionChanged += OnLightsChanged;
            foreach (var light in map.Lights) light.PropertyChanged += OnLightChanged;
        }

        Redraw();
    }

    // the PointLights for the scene, one for each placed light, at the brightness the editor's view gives them
    public IEnumerable<PointLight> CreatePoints(SceneHeights? heights, double rowsPerLevel)
    {
        _points.Clear();
        if (_map is null) yield break;

        foreach (var light in _map.Lights)
        {
            var point = LightBuilder.Create(light, heights, rowsPerLevel, 1.0);
            point.Intensity = (float) light.Intensity * editor.LightsLevel(light);
            _points[light] = point;
            yield return point;
        }
    }

    // the time shown changed (Night in the View menu): every light shows as far as its Shows setting says
    public void ApplyLevels()
    {
        foreach (var (light, point) in _points) point.Intensity = (float) light.Intensity * editor.LightsLevel(light);
    }

    public void Refresh() => Redraw();

    #endregion

    #region Input

    public void Pressed(Point world, bool leftButton)
    {
        if (_map is null) return;

        // the picked light's ring first, so a light under another's reach can still be resized
        if (leftButton && SelectedLight?.Light is { } picked && Math.Abs(Distance(picked, world) - picked.Radius) <= GrabDistance)
        {
            _drag = picked;
            _resizing = true;
            return;
        }

        if (LightAt(world) is { } hit)
        {
            Select(hit);
            if (!leftButton) return;
            _drag = hit;
            _resizing = false;
            _grabOffset = new Point(world.X - hit.X, world.Y - hit.Y);
            return;
        }

        if (!leftButton) return;

        var light = new MapLight { X = (int) Math.Round(world.X), Y = (int) Math.Round(world.Y) };
        LightPresets.Apply(light, NewKind);
        _map.Lights.Add(light);
        Select(light);
        _drag = light;
        _resizing = false;
        _grabOffset = new Point(0, 0);
    }

    public void Moved(Point world, bool inside)
    {
        if (_drag is not { } light) return;

        if (_resizing)
        {
            light.Radius = Math.Max(8, Math.Round(Distance(light, world)));
            return;
        }

        light.X = (int) Math.Clamp(Math.Round(world.X - _grabOffset.X), 0, editor.MapPixelWidth);
        light.Y = (int) Math.Clamp(Math.Round(world.Y - _grabOffset.Y), 0, editor.MapPixelHeight);
    }

    public void Released()
    {
        _drag = null;
        _resizing = false;
    }

    // a press picks the light first, so a double-click edits it
    public async Task DoubleTapped(Point world)
    {
        if (SelectedLight is not null) await editor.EditSelection();
    }

    public string CursorText(Point world)
    {
        if (SelectedLight?.Light is { } light) return $"{light.Kind}  ({light.X}, {light.Y} px)  reach {light.Radius:0} px";
        return $"({(int) world.X}, {(int) world.Y} px)";
    }

    #endregion

    #region Editing

    public bool Delete()
    {
        if (_map is null || SelectedLight?.Light is not { } light) return false;

        _map.Lights.Remove(light);
        SelectedLight = null;
        return true;
    }

    public bool Copy()
    {
        if (SelectedLight?.Light is not { } light) return false;

        _copied = Clone(light);
        OnPropertyChanged(nameof(CanPaste));
        return true;
    }

    public bool Paste(Point world)
    {
        if (_map is null || _copied is null) return false;

        var light = Clone(_copied);
        light.X = (int) Math.Round(world.X);
        light.Y = (int) Math.Round(world.Y);
        _map.Lights.Add(light);
        Select(light);
        return true;
    }

    public void Nudge(int dx, int dy, bool big)
    {
        if (SelectedLight?.Light is not { } light) return;

        var step = big ? editor.TileSize : Step;
        light.X = (int) Math.Clamp(light.X + (dx * step), 0, editor.MapPixelWidth);
        light.Y = (int) Math.Clamp(light.Y + (dy * step), 0, editor.MapPixelHeight);
    }

    // the Delete button on the toolbar
    public void DeleteSelected() => Delete();

    #endregion

    #region Private Methods

    private void Select(MapLight? light) => SelectedLight = light is null ? null : new LightModel(light, _ => Delete());

    // the light whose dot is under the point, the picked one first
    private MapLight? LightAt(Point world)
    {
        if (_map is null) return null;

        return _map.Lights
            .OrderByDescending(x => x == SelectedLight?.Light)
            .Where(x => Distance(x, world) <= GrabDistance)
            .MinBy(x => Distance(x, world));
    }

    private static double Distance(MapLight light, Point world) => Math.Sqrt(Math.Pow(world.X - light.X, 2) + Math.Pow(world.Y - light.Y, 2));

    private static MapLight Clone(MapLight light) => new()
    {
        Name = light.Name,
        Kind = light.Kind,
        X = light.X,
        Y = light.Y,
        Elevation = light.Elevation,
        Radius = light.Radius,
        Color = light.Color,
        Intensity = light.Intensity,
        Softness = light.Softness,
        Flicker = light.Flicker,
        FlickerSpeed = light.FlickerSpeed,
        Shows = light.Shows,
        CastsShadows = light.CastsShadows,
        ConeWidth = light.ConeWidth,
        ConeDirection = light.ConeDirection,
        IsOn = light.IsOn
    };

    // a light added or removed changes the scene; picking the one removed lets it go
    private void OnLightsChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        foreach (var light in e.OldItems?.OfType<MapLight>() ?? []) light.PropertyChanged -= OnLightChanged;
        foreach (var light in e.NewItems?.OfType<MapLight>() ?? []) light.PropertyChanged += OnLightChanged;
        if (SelectedLight is { } picked && e.OldItems?.Contains(picked.Light) == true) SelectedLight = null;
        editor.RebuildScene();
        Redraw();
    }

    // a light moved or changed: its PointLight follows straight away, without rebuilding the scene
    private void OnLightChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not MapLight light) return;

        if (_points.TryGetValue(light, out var point))
        {
            LightBuilder.Update(point, light, point.Heights, point.RowsPerUnit, 1.0);
            point.Intensity = (float) light.Intensity * editor.LightsLevel(light);
        }

        Redraw();
    }

    private void Redraw()
    {
        Markers.Clear();
        if (_map is null) return;

        var focused = editor.IsLightMode;
        foreach (var light in _map.Lights.OrderBy(x => x == SelectedLight?.Light))
        {
            Markers.Add(new LightMarker(light, light == SelectedLight?.Light && focused, focused));
        }
    }

    #endregion
}
