using GameLibrary.Commands;
using GameLibrary.Enumerations;
using GameLibrary.Models.Areas;
using GameLibrary.Utilities;
using MercuryLibrary.WinUI3Components;
using Microsoft.UI;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace GameMaker.UX.Models.MainPage;

/// <summary>
/// An area drawn on the map. The area stores pixels, the editor works in cells of the area grid
/// (48 pixels is a tile, smaller cells make finer collisions). An area can be given a shape: points put on its edge and
/// moved, the area is then the shape they make.
/// </summary>
public partial class MapAreaModel(MapArea area, int cellSize) : PropertyChangedUpdater
{
    #region Brushes

    private static readonly Brush AreaBrush = new SolidColorBrush(ColorHelper.FromArgb(90, 120, 190, 255));
    private static readonly Brush CollisionBrush = new SolidColorBrush(ColorHelper.FromArgb(110, 230, 60, 60));
    private static readonly Brush WaterBrush = new SolidColorBrush(ColorHelper.FromArgb(110, 40, 90, 220));
    private static readonly Brush HeatHazeBrush = new SolidColorBrush(ColorHelper.FromArgb(110, 240, 90, 30));
    private static readonly Brush WaterfallBrush = new SolidColorBrush(ColorHelper.FromArgb(110, 90, 200, 230));
    private static readonly Brush FootstepBrush = new SolidColorBrush(ColorHelper.FromArgb(110, 80, 200, 110));
    private static readonly Brush LevelChangeBrush = new SolidColorBrush(ColorHelper.FromArgb(120, 240, 170, 40));
    private static readonly Brush SelectedBrush = new SolidColorBrush(ColorHelper.FromArgb(255, 0xFB, 0xED, 0xAF));

    // how wide a corner handle is drawn, pixels
    public const double HandleSize = 10;

    #endregion

    #region Properties

    public MapArea Area => area;

    public double X => area.OffsetX;

    public double Y => area.OffsetY;

    public double Width => area.Width;

    public double Height => area.Height;

    public string Name
    {
        get => area.Name;
        set
        {
            if (area.Name == value) return;
            area.Name = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Label));
        }
    }

    public MapAreaType AreaType
    {
        get => area.AreaType;
        set
        {
            if (area.AreaType == value) return;
            area.AreaType = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Fill));
            OnPropertyChanged(nameof(Label));
            OnPropertyChanged(nameof(IsFootstep));
            OnPropertyChanged(nameof(IsCollision));
            OnPropertyChanged(nameof(Bars));
            OnPropertyChanged(nameof(IsHeatHaze));
            OnPropertyChanged(nameof(IsWater));
            OnPropertyChanged(nameof(IsWaterfall));
            OnPropertyChanged(nameof(Handles));
            OnBlocksChanged();
        }
    }

    public bool IsFootstep => area.AreaType == MapAreaType.Footstep;

    public bool IsCollision => area.AreaType == MapAreaType.Collision;

    public bool IsHeatHaze => area.AreaType == MapAreaType.HeatHaze;

    public bool IsWater => area.AreaType == MapAreaType.Water;

    public bool IsWaterfall => area.AreaType == MapAreaType.Waterfall;

    public bool IsShaped => area.IsShaped;

    public RelayCommand MakeRectangleCommand => field ??= new RelayCommand(MakeRectangle);

    // the area's edge from its top left, drawn as its fill
    public PointCollection Outline
    {
        get
        {
            var points = new PointCollection();
            foreach (var (x, y) in area.Outline()) points.Add(new Point(x - area.OffsetX, y - area.OffsetY));
            return points;
        }
    }

    public Brush? OutlineStroke => IsSelected ? SelectedBrush : null;

    // the corners that can be dragged, shown on the selected area
    public AreaHandle[] Handles => IsSelected
        ? [.. area.Outline().Select((p, i) => new AreaHandle(p.X - area.OffsetX - (HandleSize / 2), p.Y - area.OffsetY - (HandleSize / 2), HandleSize, i))]
        : [];

    // a collision's walled off sides: every edge facing a side it blocks gets a bar, an edge without one can be walked onto
    public AreaBar[] Bars
    {
        get
        {
            if (!IsCollision) return [];

            // drawn just inside the edge
            return
            [
                .. AreaShape.WalledEdges(area).Select(e => new AreaBar(e.X1 - area.OffsetX - (e.NormalX * 2), e.Y1 - area.OffsetY - (e.NormalY * 2),
                    e.X2 - area.OffsetX - (e.NormalX * 2), e.Y2 - area.OffsetY - (e.NormalY * 2)))
            ];
        }
    }

    // the level the area is on, a level change area moves whoever steps into it to this level
    public int Level
    {
        get => area.Level;
        set
        {
            if (area.Level == value) return;
            area.Level = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Label));
        }
    }

    public bool BlocksUp
    {
        get => area.BlocksUp;
        set
        {
            if (area.BlocksUp == value) return;
            area.BlocksUp = value;
            OnBlocksChanged();
        }
    }

    public bool BlocksDown
    {
        get => area.BlocksDown;
        set
        {
            if (area.BlocksDown == value) return;
            area.BlocksDown = value;
            OnBlocksChanged();
        }
    }

    public bool BlocksLeft
    {
        get => area.BlocksLeft;
        set
        {
            if (area.BlocksLeft == value) return;
            area.BlocksLeft = value;
            OnBlocksChanged();
        }
    }

    public bool BlocksRight
    {
        get => area.BlocksRight;
        set
        {
            if (area.BlocksRight == value) return;
            area.BlocksRight = value;
            OnBlocksChanged();
        }
    }

    // the level shows on any area off the ground, and always on a level change so it's clear where it leads
    public string Label
    {
        get
        {
            var name = area.AreaType == MapAreaType.Area && !string.IsNullOrEmpty(area.Name) ? area.Name : area.AreaType.GetDisplayName();
            return area.Level != 0 || area.AreaType == MapAreaType.LevelChange ? $"{name} (L{area.Level})" : name;
        }
    }

    // the color picked for the area, Default is its type's color
    public AreaColorOption ColorOption
    {
        get => AreaColorOption.All.FirstOrDefault(x => x.Color == area.Color) ?? AreaColorOption.All[0];
        set
        {
            if (value is null || area.Color == value.Color) return;
            area.Color = value.Color;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Fill));
        }
    }

    public Brush Fill => area.Color?.GetHex()?.ToColor() is { } picked
        ? new SolidColorBrush(ColorHelper.FromArgb(110, picked.R, picked.G, picked.B))
        : TypeFill;

    private Brush TypeFill => area.AreaType switch
    {
        MapAreaType.Collision => CollisionBrush,
        MapAreaType.Water => WaterBrush,
        MapAreaType.Footstep => FootstepBrush,
        MapAreaType.LevelChange => LevelChangeBrush,
        MapAreaType.HeatHaze => HeatHazeBrush,
        MapAreaType.Waterfall => WaterfallBrush,
        _ => AreaBrush
    };

    // the size of one cell in pixels, follows the area grid picked in the editor
    public int CellSize
    {
        get => cellSize;
        set
        {
            if (value <= 0 || value == cellSize) return;
            cellSize = value;
            OnPropertyChanged();
            OnBoundsChanged();
        }
    }

    public int CellX
    {
        get => area.OffsetX / cellSize;
        set
        {
            area.OffsetX = Math.Max(0, value) * cellSize;
            OnBoundsChanged();
        }
    }

    public int CellY
    {
        get => area.OffsetY / cellSize;
        set
        {
            area.OffsetY = Math.Max(0, value) * cellSize;
            OnBoundsChanged();
        }
    }

    // a shape is stretched to the new size
    public int CellWidth
    {
        get => area.Width / cellSize;
        set
        {
            var width = Math.Max(1, value) * cellSize;
            if (area.IsShaped && area.Width > 0) area.Points = [.. area.Points.Select(p => p with { X = (int) Math.Round(p.X * (double) width / area.Width) })];
            area.Width = width;
            OnBoundsChanged();
        }
    }

    public int CellHeight
    {
        get => area.Height / cellSize;
        set
        {
            var height = Math.Max(1, value) * cellSize;
            if (area.IsShaped && area.Height > 0) area.Points = [.. area.Points.Select(p => p with { Y = (int) Math.Round(p.Y * (double) height / area.Height) })];
            area.Height = height;
            OnBoundsChanged();
        }
    }

    public bool IsSelected
    {
        get;
        set
        {
            if (!SetField(ref field, value)) return;
            OnPropertyChanged(nameof(OutlineStroke));
            OnPropertyChanged(nameof(Handles));
        }
    }

    #endregion

    #region Methods

    public bool Contains(double worldX, double worldY) => area.Contains(worldX, worldY);

    // the corner within reach of a point (map pixels), or none
    public int? CornerAt(double worldX, double worldY, double reach)
    {
        var outline = area.Outline();
        for (var i = 0; i < outline.Length; i++)
        {
            if (Math.Abs(outline[i].X - worldX) <= reach && Math.Abs(outline[i].Y - worldY) <= reach) return i;
        }

        return null;
    }

    // the edge within reach of a point (map pixels), by the index of the corner it starts at, or none
    public int? EdgeAt(double worldX, double worldY, double reach)
    {
        var outline = area.Outline();
        for (var i = 0; i < outline.Length; i++)
        {
            if (AreaShape.Distance(outline[i], outline[(i + 1) % outline.Length], worldX, worldY) <= reach) return i;
        }

        return null;
    }

    // a new corner on the edge after corner `after`, at a point on the map. The rectangle becomes a shape first
    public int AddCorner(int after, int worldX, int worldY)
    {
        Shape();
        var index = after + 1;
        area.Points.Insert(index, new AreaPoint(worldX - area.OffsetX, worldY - area.OffsetY));
        Fit();
        return index;
    }

    public void MoveCorner(int index, int worldX, int worldY)
    {
        Shape();
        if (index < 0 || index >= area.Points.Count) return;

        area.Points[index] = new AreaPoint(worldX - area.OffsetX, worldY - area.OffsetY);
        Fit();
    }

    // a shape keeps at least three corners
    public bool RemoveCorner(int index)
    {
        Shape();
        if (area.Points.Count <= 3 || index < 0 || index >= area.Points.Count) return false;

        area.Points.RemoveAt(index);
        Fit();
        return true;
    }

    // back to the box round the shape
    public void MakeRectangle()
    {
        area.Points = [];
        OnBoundsChanged();
    }

    public void MoveTo(int x, int y)
    {
        area.OffsetX = x;
        area.OffsetY = y;
        OnBoundsChanged();
    }

    #endregion

    #region Private Methods

    // the rectangle's corners become the shape's first points
    private void Shape()
    {
        if (area.IsShaped) return;
        area.Points = [new AreaPoint(0, 0), new AreaPoint(area.Width, 0), new AreaPoint(area.Width, area.Height), new AreaPoint(0, area.Height)];
    }

    // the area's box is kept round its corners, the points measured from its top left
    private void Fit()
    {
        var left = area.Points.Min(p => p.X);
        var top = area.Points.Min(p => p.Y);
        area.Points = [.. area.Points.Select(p => new AreaPoint(p.X - left, p.Y - top))];
        area.OffsetX += left;
        area.OffsetY += top;
        area.Width = Math.Max(1, area.Points.Max(p => p.X));
        area.Height = Math.Max(1, area.Points.Max(p => p.Y));
        OnBoundsChanged();
    }

    private void OnBlocksChanged()
    {
        OnPropertyChanged(nameof(BlocksUp));
        OnPropertyChanged(nameof(BlocksDown));
        OnPropertyChanged(nameof(BlocksLeft));
        OnPropertyChanged(nameof(BlocksRight));
        OnPropertyChanged(nameof(Bars));
    }

    private void OnBoundsChanged()
    {
        OnPropertyChanged(nameof(X));
        OnPropertyChanged(nameof(Y));
        OnPropertyChanged(nameof(Width));
        OnPropertyChanged(nameof(Height));
        OnPropertyChanged(nameof(CellX));
        OnPropertyChanged(nameof(CellY));
        OnPropertyChanged(nameof(CellWidth));
        OnPropertyChanged(nameof(CellHeight));
        OnPropertyChanged(nameof(Outline));
        OnPropertyChanged(nameof(Handles));
        OnPropertyChanged(nameof(Bars));
        OnPropertyChanged(nameof(IsShaped));
    }

    #endregion
}
