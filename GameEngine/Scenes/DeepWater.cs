using GameEngine.Models;
using GameEngine.Services.GameState;
using GameLibrary.Enumerations;
using GameLibrary.Services.GameData;

namespace GameEngine.Scenes;

/// <summary>
/// Stops walking where a water area says its water is too deep (MapArea.StopsWalking). The depth is the water's at its
/// current level under the middle of the feet, the same point the character is drawn wading from, so the line moves with
/// the tide. Someone already in too deep (the water rose around them) can only move out: to shallower water, or closer
/// to the nearest place they can stand. Everything here is in scaled map pixels, like the hitboxes.
/// </summary>
public class DeepWater(IGameDataService gameDataService, IGameStateService gameStateService, MapWater mapWater)
{
    #region Constants

    // map pixels to a cell of the way out
    private const int Cell = 8;

    #endregion

    #region Fields

    // the way out for each level and size of feet, only worked out once someone is in too deep
    private readonly Dictionary<(int Level, double Width, double Height), WayOut> _waysOut = [];
    private int _map = -1;

    #endregion

    #region Methods

    // whether the water stops the hitboxes from moving to where they're projected. No current ones asks about the place
    // itself. The first hitbox is the feet
    public bool Blocks(MapHitbox[] current, MapHitbox[] projected, int level)
    {
        if (!mapWater.StopsWalking || projected.Length == 0) return false;

        var (toX, toY) = Feet(projected[0]);
        var to = mapWater.OverLimit(toX, toY, level);
        if (to <= 0) return false;
        if (current.Length == 0) return true;

        var (fromX, fromY) = Feet(current[0]);
        var from = mapWater.OverLimit(fromX, fromY, level);
        if (from <= 0) return true;
        if (to < from) return false;

        // on a flat floor, or over a hump with deeper water all round it, no step is shallower: the way out decides
        var steps = StepsOut(current[0], level);
        return StepsAt(steps, toX, toY) > StepsAt(steps, fromX, fromY);
    }

    // whether the water is too deep to stand in with the middle of the feet at a point
    public bool TooDeep(double x, double y, int level)
    {
        if (!mapWater.StopsWalking) return false;

        var scale = gameDataService.ScaleFactor;
        return mapWater.OverLimit((float) (x / scale), (float) (y / scale) - 1, level) > 0;
    }

    #endregion

    #region Private Methods

    // the middle of the bottom of a hitbox, in unscaled map pixels
    private (float X, float Y) Feet(MapHitbox box)
    {
        var scale = gameDataService.ScaleFactor;
        return ((float) ((box.X + (box.Width / 2.0)) / scale), (float) ((box.Y + box.Height) / scale) - 1);
    }

    private int StepsAt(int[] steps, float x, float y)
    {
        var (columns, rows) = Cells();
        var column = Math.Clamp((int) (x / Cell), 0, columns - 1);
        var row = Math.Clamp((int) (y / Cell), 0, rows - 1);
        return steps[(row * columns) + column];
    }

    private (int Columns, int Rows) Cells()
    {
        var map = gameStateService.ActiveMap!;
        return (Math.Max(1, map.Width * gameDataService.GridSize / Cell), Math.Max(1, map.Height * gameDataService.GridSize / Cell));
    }

    // how many cells each cell is from the nearest one these feet can stand on, going round the walls. Cells with no way
    // out (and the walls) are as far as can be, so someone shut in deep water moves freely instead of being stuck
    private int[] StepsOut(MapHitbox feet, int level)
    {
        if (_map != mapWater.MapVersion)
        {
            _waysOut.Clear();
            _map = mapWater.MapVersion;
        }

        var key = (level, feet.Width, feet.Height);
        if (!_waysOut.TryGetValue(key, out var way)) _waysOut[key] = way = new WayOut(Walls(feet, level));
        // while a level is easing to a new one the last steps do, they're worked out again once it's there
        if (way.Steps is { } known && (way.Levels == mapWater.LevelVersion || mapWater.IsChanging)) return known;

        var (columns, rows) = Cells();
        var steps = new int[columns * rows];
        Array.Fill(steps, int.MaxValue);
        var waiting = new Queue<int>();
        for (var i = 0; i < steps.Length; i++)
        {
            if (way.Walls[i] || mapWater.OverLimit(CenterOf(i % columns), CenterOf(i / columns), level) > 0) continue;

            steps[i] = 0;
            waiting.Enqueue(i);
        }

        while (waiting.TryDequeue(out var i))
        {
            var column = i % columns;
            if (column > 0) Reach(i - 1, steps[i] + 1);
            if (column < columns - 1) Reach(i + 1, steps[i] + 1);
            if (i >= columns) Reach(i - columns, steps[i] + 1);
            if (i < steps.Length - columns) Reach(i + columns, steps[i] + 1);
        }

        way.Steps = steps;
        way.Levels = mapWater.LevelVersion;
        return steps;

        void Reach(int cell, int far)
        {
            if (way.Walls[cell] || steps[cell] != int.MaxValue) return;
            steps[cell] = far;
            waiting.Enqueue(cell);
        }
    }

    private static float CenterOf(int cell) => (cell + 0.5f) * Cell;

    // the cells these feet can't be in for a solid wall or a prop's footprint
    private bool[] Walls(MapHitbox feet, int level)
    {
        var scale = gameDataService.ScaleFactor;
        var (width, height) = (feet.Width / scale, feet.Height / scale);
        var solid = gameStateService.MapAreas
            .Where(x => x.AreaType == MapAreaType.Collision && x.Level == level && x is { BlocksUp: true, BlocksDown: true, BlocksLeft: true, BlocksRight: true })
            .ToArray();
        var (columns, rows) = Cells();
        var walls = new bool[columns * rows];
        for (var i = 0; i < walls.Length; i++)
        {
            var left = CenterOf(i % columns) - (width / 2.0);
            var top = CenterOf(i / columns) + 1 - height;
            walls[i] = solid.Any(x => x.Overlaps(left, top, width, height));
        }

        return walls;
    }

    #endregion

    #region Types

    private sealed class WayOut(bool[] walls)
    {
        public bool[] Walls => walls;

        public int[]? Steps { get; set; }

        // the water levels the steps were worked out at
        public int Levels { get; set; }
    }

    #endregion
}
