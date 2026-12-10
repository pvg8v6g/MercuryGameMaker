using GameLibrary.Enumerations;
using GameLibrary.Models.Areas;
using GameLibrary.Utilities;
using MercuryLibrary.WinUI3Components;
using Microsoft.UI;
using Microsoft.UI.Xaml.Media;

namespace GameMaker.UX.Models.MainPage;

/// <summary>
/// An area drawn on the map. The area stores pixels, the editor works in cells of the area grid
/// (48 pixels is a tile, smaller cells make finer collisions).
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
            OnPropertyChanged(nameof(IsHeatHaze));
            OnPropertyChanged(nameof(IsWater));
            OnPropertyChanged(nameof(IsWaterfall));
            OnBlocksChanged();
        }
    }

    public bool IsFootstep => area.AreaType == MapAreaType.Footstep;

    public bool IsCollision => area.AreaType == MapAreaType.Collision;

    public bool IsHeatHaze => area.AreaType == MapAreaType.HeatHaze;

    public bool IsWater => area.AreaType == MapAreaType.Water;

    public bool IsWaterfall => area.AreaType == MapAreaType.Waterfall;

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

    // a bar on the side a collision is walled off from: moving up onto the area comes in through its bottom edge
    public bool ShowBottomBar => IsCollision && area.BlocksUp;

    public bool ShowTopBar => IsCollision && area.BlocksDown;

    public bool ShowRightBar => IsCollision && area.BlocksLeft;

    public bool ShowLeftBar => IsCollision && area.BlocksRight;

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

    public int CellWidth
    {
        get => area.Width / cellSize;
        set
        {
            area.Width = Math.Max(1, value) * cellSize;
            OnBoundsChanged();
        }
    }

    public int CellHeight
    {
        get => area.Height / cellSize;
        set
        {
            area.Height = Math.Max(1, value) * cellSize;
            OnBoundsChanged();
        }
    }

    public bool IsSelected
    {
        get;
        set => SetField(ref field, value);
    }

    #endregion

    #region Methods

    public bool Contains(double worldX, double worldY)
    {
        return worldX >= X && worldX < X + Width && worldY >= Y && worldY < Y + Height;
    }

    public void MoveTo(int x, int y)
    {
        area.OffsetX = x;
        area.OffsetY = y;
        OnBoundsChanged();
    }

    #endregion

    #region Private Methods

    private void OnBlocksChanged()
    {
        OnPropertyChanged(nameof(BlocksUp));
        OnPropertyChanged(nameof(BlocksDown));
        OnPropertyChanged(nameof(BlocksLeft));
        OnPropertyChanged(nameof(BlocksRight));
        OnPropertyChanged(nameof(ShowBottomBar));
        OnPropertyChanged(nameof(ShowTopBar));
        OnPropertyChanged(nameof(ShowRightBar));
        OnPropertyChanged(nameof(ShowLeftBar));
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
    }

    #endregion
}
