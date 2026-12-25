using GameLibrary.Enumerations;
using GameLibrary.Models.GameMaps;

namespace GameLibrary.Models.Areas;

/// <summary>
/// The cliffs and walls painted on a map with the Terrain tool, as one collision area in the shape of their rock. Made when
/// a map is loaded, never saved: what's painted is.
/// </summary>
public partial class TerrainArea : MapArea
{
    #region Fields

    private readonly bool[] _blocked;
    private readonly int _columns;
    private readonly int _rows;

    #endregion

    #region Constructors

    private TerrainArea(MapTerrain terrain)
    {
        _blocked = terrain.Blocked;
        _columns = terrain.Columns;
        _rows = terrain.Rows;
        AreaType = MapAreaType.Collision;
        Width = _columns * MapTerrain.CellSize;
        Height = _rows * MapTerrain.CellSize;
    }

    #endregion

    #region Methods

    // none when nothing painted on the map stops anyone
    public static TerrainArea? For(GameMap map)
    {
        return map.Terrain is { StopsWalking: true } terrain && terrain.Blocked.Length == terrain.Columns * terrain.Rows && terrain.Blocked.Contains(true)
            ? new TerrainArea(terrain)
            : null;
    }

    public override bool Contains(double x, double y)
    {
        var column = (int) Math.Floor(x / MapTerrain.CellSize);
        var row = (int) Math.Floor(y / MapTerrain.CellSize);
        return column >= 0 && row >= 0 && column < _columns && row < _rows && _blocked[(row * _columns) + column];
    }

    public override bool Overlaps(double x, double y, double width, double height, double scale = 1) => Covered(x, y, width, height, scale) > 0;

    // how many blocked cells a box is on, in map pixels times the scale. Only touching one's edge doesn't count
    public int Covered(double x, double y, double width, double height, double scale)
    {
        const double edge = 0.001;
        var cell = MapTerrain.CellSize * scale;
        var left = Math.Max(0, (int) Math.Floor((x + edge) / cell));
        var top = Math.Max(0, (int) Math.Floor((y + edge) / cell));
        var right = Math.Min(_columns - 1, (int) Math.Floor((x + width - edge) / cell));
        var bottom = Math.Min(_rows - 1, (int) Math.Floor((y + height - edge) / cell));
        var count = 0;
        for (var row = top; row <= bottom; row++)
        for (var column = left; column <= right; column++)
        {
            if (_blocked[(row * _columns) + column]) count++;
        }

        return count;
    }

    // the blocked cells as few boxes, in map pixels, to draw them
    public IEnumerable<(int X, int Y, int Width, int Height)> Boxes()
    {
        const int cell = MapTerrain.CellSize;
        var done = new bool[_blocked.Length];
        for (var row = 0; row < _rows; row++)
        for (var column = 0; column < _columns; column++)
        {
            if (!Free(column, row)) continue;

            var wide = 1;
            while (column + wide < _columns && Free(column + wide, row)) wide++;
            var tall = 1;
            while (row + tall < _rows && Enumerable.Range(column, wide).All(x => Free(x, row + tall))) tall++;
            for (var r = row; r < row + tall; r++) Array.Fill(done, true, (r * _columns) + column, wide);
            yield return (column * cell, row * cell, wide * cell, tall * cell);
        }

        bool Free(int column, int row) => _blocked[(row * _columns) + column] && !done[(row * _columns) + column];
    }

    #endregion
}
