namespace GameLibrary.Terrain;

/// <summary>
/// The shape of a map's ground, sculpted from its painting: walkable ground at its painted level, cliffs grown into peaks
/// and valleys, and rock lumps down every wall. One value every <see cref="Step"/> map pixels, in metres, with a margin
/// round the map because rock standing off its edge shows on it.
/// </summary>
public sealed class TerrainShape
{
    #region Constants

    public const int Step = 2;

    private const int Margin = 160;

    // rock south of the map stands up into it, so there's at least this much room there, more when something is taller
    private const int SouthMargin = 560;

    private const float CellsPerMetre = TerrainLook.PixelsPerMetre / Step;

    #endregion

    #region Fields

    private readonly TerrainPainting _painting;
    private readonly TerrainLook _look;

    #endregion

    #region Constructors

    public TerrainShape(TerrainPainting painting, TerrainLook look)
    {
        _painting = painting;
        _look = look;
        Columns = (painting.Width + (Margin * 2)) / Step;
        var tallest = (MathF.Max(0, painting.Levels.Max()) + (painting.CliffHeights.Max() * 1.3f)) * look.RowsPerLevel;
        Rows = (painting.Height + Margin + Math.Max(SouthMargin, (int) tallest + Margin)) / Step;
        Heights = [];
        Rock = [];
        Shade = [];
        Build();
    }

    #endregion

    #region Properties

    public int Columns { get; }

    public int Rows { get; }

    // metres, 0 is Level 0
    public float[] Heights { get; private set; }

    // 1 where it's rock, 0 where it's ground
    public float[] Rock { get; private set; }

    // 1 where a peak behind it (up the picture) puts it in shade
    public float[] Shade { get; private set; }

    public static int Left => Margin;

    public static int Top => Margin;

    #endregion

    #region Methods

    private void Build()
    {
        var count = Columns * Rows;
        var seed = _look.Seed;
        var ground = new float[count];
        var cliff = new float[count];
        var tall = new float[count];
        var warpX = new float[count];
        var warpY = new float[count];
        var gully = new float[count];

        // the painting, read a little off to one side so its edges wander
        Parallel.For(0, Rows, r =>
        {
            for (var c = 0; c < Columns; c++)
            {
                var i = (r * Columns) + c;
                var px = (c * Step) - Margin;
                var py = (r * Step) - Margin;
                var x = (px + _painting.OriginX) / TerrainLook.PixelsPerMetre;
                var y = (py + _painting.OriginY) / TerrainLook.PixelsPerMetre;
                var wander = _look.Wander * TerrainLook.PixelsPerMetre;
                var from = _painting.Index(px + (int) MathF.Round(TerrainNoise.Layered(seed, 1, x, y, 3, 3) * wander),
                    py + (int) MathF.Round(TerrainNoise.Layered(seed, 2, x, y, 3, 3) * wander));
                ground[i] = _painting.Levels[from] * TerrainLook.LevelHeight;
                cliff[i] = _painting.Cliffs[from] ? 1 : 0;
                tall[i] = _painting.Cliffs[from] ? _painting.CliffHeights[from] : 0;
                warpX[i] = TerrainNoise.Layered(seed, 3, x, y, 3, 3) * 0.9f * CellsPerMetre;
                warpY[i] = TerrainNoise.Layered(seed, 4, x, y, 3, 3) * 0.9f * CellsPerMetre;
                gully[i] = 1 - (0.55f * MathF.Min(1, MathF.Abs(TerrainNoise.Layered(seed, 5, x, y, 1.4f, 3)) / 13.9f));
            }
        });

        // cliffs stand on whatever ground is round them, so there's no drop between high ground and the rock above it
        if (cliff.Any(v => v > 0))
        {
            var open = Array.ConvertAll(cliff, v => 1 - v);
            var filled = new float[count];
            for (var i = 0; i < count; i++) filled[i] = ground[i] * open[i];
            filled = Blur(filled, 1.5f);
            var weight = Blur(open, 1.5f);
            var nearest = Array.ConvertAll(ground, v => v);
            for (var i = 0; i < count; i++)
                if (cliff[i] > 0) nearest[i] = weight[i] > 0.0001f ? filled[i] / weight[i] : 0;
            ground = nearest;
        }

        var soft = Blur(ground, 0.15f);
        var peaks = Peaks(cliff, tall, warpX, warpY);
        if (_look.Spill > 0 && cliff.Any(v => v > 0)) KeepClose(peaks, Array.ConvertAll(cliff, v => v > 0));
        var lumps = WallLumps(ground, warpX, warpY, gully);
        var reach = PassageReach(ground);
        var under = Blur(ground, 0.3f);
        var body = Blur(cliff, 1.2f);
        var heights = new float[count];
        var face = new float[count];
        for (var i = 0; i < count; i++)
        {
            var lump = lumps[i] > soft[i] ? soft[i] + ((lumps[i] - soft[i]) * reach[i]) : lumps[i];
            var peak = peaks[i] <= 0 ? float.MinValue : (peaks[i] * gully[i] * _look.PeakHeight) + (under[i] * MathF.Min(1, peaks[i] * 20));
            heights[i] = MathF.Max(MathF.Max(soft[i], peak), lump);
            face[i] = Math.Clamp((heights[i] - soft[i] - 0.08f) / 0.25f, 0, 1);
        }

        face = Blur(face, 0.05f);
        var rock = new float[count];
        for (var i = 0; i < count; i++)
        {
            var area = Math.Clamp(body[i], 0, 1);
            var shape = MathF.Max(MathF.Max(area * area * (3 - (2 * area)), face[i]), Math.Clamp(peaks[i] * 4, 0, 1));
            rock[i] = Math.Clamp((shape - 0.08f) / 0.25f, 0, 1);
        }

        Rock = Blur(rock, 0.12f);
        for (var i = 0; i < count; i++) Rock[i] = MathF.Min(1, Rock[i] * 1.4f);
        Heights = heights;
        Shade = PeakShade(heights);
    }

    // peaks scattered over the cliffs, the highest winning everywhere, so valleys form between them
    private float[] Peaks(float[] cliff, float[] tall, float[] warpX, float[] warpY)
    {
        var result = new float[cliff.Length];
        if (!cliff.Any(v => v > 0)) return result;

        var mask = Blur(cliff, 0.6f);
        var wide = Blur(cliff, 6.0f);
        var painted = Blur(tall, 0.6f);
        var spacing = _look.PeakSpacing * CellsPerMetre;
        var cones = new List<Cone>();
        foreach (var (kx, ky, x, y) in Spots(spacing, 100))
        {
            var here = At(mask, x, y);
            if (here < 0.15f) continue;

            // a small outcrop gets lower, rounder peaks
            var size = Math.Clamp((At(wide, x, y) - 0.15f) / 0.3f, 0.4f, 1);
            var top = (0.55f + (0.45f * here)) * (_look.PeakLow + ((_look.PeakHigh - _look.PeakLow) * TerrainNoise.Random(_look.Seed, 102, kx, ky))) * size;

            // painted at a height of its own: the peaks come close to it, even on a small outcrop
            if (At(painted, x, y) / here is > 0.01f and var levels)
                top = levels * TerrainLook.LevelHeight / _look.PeakHeight * (0.8f + (0.3f * TerrainNoise.Random(_look.Seed, 102, kx, ky))) * (0.7f + (0.3f * here));
            cones.Add(new Cone(x, y, spacing * (0.8f + (0.5f * TerrainNoise.Random(_look.Seed, 103, kx, ky))),
                0.7f + (0.6f * TerrainNoise.Random(_look.Seed, 104, kx, ky)), 0.7f + (0.6f * TerrainNoise.Random(_look.Seed, 105, kx, ky)),
                0, top, _look.PeakRound + ((1 - size) * 0.6f)));
        }

        Stamp(result, cones, warpX, warpY, null);
        return result;
    }

    // rock down every wall, from the lower ground up to the higher. A wall facing away (north) gets none: it isn't seen
    private float[] WallLumps(float[] ground, float[] warpX, float[] warpY, float[] gully)
    {
        var result = new float[ground.Length];
        Array.Fill(result, float.MinValue);
        var spacing = _look.PeakSpacing * _look.WallLumpSpacing * CellsPerMetre;
        var cones = new List<Cone>();
        foreach (var (kx, ky, x, y) in Spots(spacing, 200))
        {
            var radius = spacing * (0.8f + (0.5f * TerrainNoise.Random(_look.Seed, 206, kx, ky)));
            var low = float.MaxValue;
            var high = float.MinValue;
            var towardX = 0.0f;
            var towardY = 0.0f;
            for (var a = 0; a < 16; a++)
            {
                var (sin, cos) = MathF.SinCos(a * MathF.Tau / 16);
                var value = At(ground, x + (cos * radius * 0.45f), y + (sin * radius * 0.45f));
                low = MathF.Min(low, value);
                high = MathF.Max(high, value);
                towardX += cos * value;
                towardY += sin * value;
            }

            if (high - low < _look.SmallestWall || (towardY > 0 && towardY > 0.6f * MathF.Abs(towardX))) continue;

            cones.Add(new Cone(x, y, radius, 0.7f + (0.6f * TerrainNoise.Random(_look.Seed, 203, kx, ky)), 0.7f + (0.6f * TerrainNoise.Random(_look.Seed, 204, kx, ky)),
                low, low + ((high - low) * (0.8f + (0.2f * TerrainNoise.Random(_look.Seed, 202, kx, ky)))), _look.PeakRound));
        }

        Stamp(result, cones, warpX, warpY, gully);
        return result;
    }

    // a loose grid of spots over the whole world, each shifted at random. The same spot always lands in the same place
    private IEnumerable<(int Kx, int Ky, float X, float Y)> Spots(float spacing, int layer)
    {
        var left = (_painting.OriginX - Margin) / (float) Step;
        var top = (_painting.OriginY - Margin) / (float) Step;
        var stepX = spacing * 0.9f;
        var stepY = spacing * 0.8f;
        for (var ky = (int) MathF.Floor((top - spacing) / stepY); ky <= (top + Rows + spacing) / stepY; ky++)
        for (var kx = (int) MathF.Floor((left - spacing) / stepX); kx <= (left + Columns + spacing) / stepX; kx++)
        {
            yield return (kx, ky, (kx * stepX) - left + ((TerrainNoise.Random(_look.Seed, layer, kx, ky) - 0.5f) * 0.8f * spacing),
                (ky * stepY) - top + ((TerrainNoise.Random(_look.Seed, layer + 1, kx, ky) - 0.5f) * 0.8f * spacing));
        }
    }

    private void Stamp(float[] target, List<Cone> cones, float[] warpX, float[] warpY, float[]? gully)
    {
        var warp = 0.0f;
        for (var i = 0; i < warpX.Length; i++) warp = MathF.Max(warp, MathF.Max(MathF.Abs(warpX[i]), MathF.Abs(warpY[i])));

        // bands of rows side by side: no two threads ever write the same row
        const int band = 32;
        Parallel.For(0, (Rows + band - 1) / band, b =>
        {
            foreach (var cone in cones)
            {
                var room = (cone.Radius * MathF.Sqrt(1 + (2 * cone.Round)) / 0.7f) + warp + 2;
                var firstRow = Math.Max(b * band, (int) (cone.Y - room));
                var lastRow = Math.Min(Math.Min(Rows, (b + 1) * band) - 1, (int) (cone.Y + room));
                var firstColumn = Math.Max(0, (int) (cone.X - room));
                var lastColumn = Math.Min(Columns - 1, (int) (cone.X + room));
                var round = cone.Round * cone.Radius;
                for (var r = firstRow; r <= lastRow; r++)
                for (var c = firstColumn; c <= lastColumn; c++)
                {
                    var i = (r * Columns) + c;
                    var dx = (c + warpX[i] - cone.X) * cone.ScaleX;
                    var dy = (r + warpY[i] - cone.Y) * cone.ScaleY;
                    var away = MathF.Sqrt((dx * dx) + (dy * dy) + (round * round)) - round;
                    if (away >= cone.Radius) continue;

                    var profile = MathF.Pow(1 - (away / cone.Radius), _look.PeakPower) * (gully?[i] ?? 1);
                    target[i] = MathF.Max(target[i], cone.Low + ((cone.High - cone.Low) * profile));
                }
            }
        });
    }

    // how far the rock may reach from its wall: all the way in the open, only a little in a passage with higher ground on
    // both sides, its mouth included
    private float[] PassageReach(float[] ground)
    {
        var result = new float[ground.Length];
        Array.Fill(result, 1.0f);
        var width = (int) (_look.PassageWidth * CellsPerMetre);
        var floors = new HashSet<float>(_painting.Levels.Select(v => v * TerrainLook.LevelHeight));
        var highest = floors.Max();
        if (floors.Count > 32) floors = _look.Spill > 0 ? [.. floors.Select(v => MathF.Round(v))] : [0];

        foreach (var floor in floors.Where(v => v < highest))
        {
            var high = Array.ConvertAll(ground, v => v > floor + 0.5f);
            if (_look.Spill > 0)
            {
                var reach = Enumerable.Repeat(1.0f, ground.Length).ToArray();
                KeepClose(reach, high);
                for (var i = 0; i < ground.Length; i++)
                    if (!high[i] && MathF.Abs(ground[i] - floor) <= 0.5f) result[i] = MathF.Min(result[i], reach[i]);
            }

            var passage = new float[ground.Length];
            var any = 0;
            Parallel.For(0, Rows, r =>
            {
                for (var c = 0; c < Columns; c++)
                {
                    var i = (r * Columns) + c;
                    if (high[i] || MathF.Abs(ground[i] - floor) > 0.5f) continue;
                    if ((!Near(high, c, r, 1, 0, width) || !Near(high, c, r, -1, 0, width)) && (!Near(high, c, r, 0, 1, width) || !Near(high, c, r, 0, -1, width))) continue;

                    passage[i] = 1;
                    Interlocked.Exchange(ref any, 1);
                }
            });
            if (any == 0) continue;

            var grown = Blur(passage, 1.2f);
            var distance = Distance(high);
            var hug = _look.PassageRock * CellsPerMetre;
            for (var i = 0; i < ground.Length; i++)
            {
                if (grown[i] <= 0.12f || high[i]) continue;
                var near = Math.Clamp(1 - (distance[i] / hug), 0, 1);
                result[i] = MathF.Min(result[i], near * near * (3 - (2 * near)));
            }
        }

        return result;
    }

    // fades values out over the Spill past an edge: all of it inside, nothing further out
    private void KeepClose(float[] values, bool[] inside)
    {
        var distance = Distance(inside);
        var spill = _look.Spill * CellsPerMetre;
        for (var i = 0; i < values.Length; i++)
        {
            var near = Math.Clamp(1 - (distance[i] / spill), 0, 1);
            values[i] *= near * near * (3 - (2 * near));
        }
    }

    private bool Near(bool[] high, int c, int r, int dx, int dy, int width)
    {
        for (var k = 1; k <= width; k++)
        {
            c += dx;
            r += dy;
            if (c < 0 || r < 0 || c >= Columns || r >= Rows) return false;
            if (high[(r * Columns) + c]) return true;
        }

        return false;
    }

    // cells to the nearest one that's set, counted sideways and up and down
    private float[] Distance(bool[] set)
    {
        var d = Array.ConvertAll(set, v => v ? 0.0f : 100000.0f);
        for (var r = 0; r < Rows; r++)
        for (var c = 0; c < Columns; c++)
        {
            var i = (r * Columns) + c;
            if (c > 0) d[i] = MathF.Min(d[i], d[i - 1] + 1);
            if (r > 0) d[i] = MathF.Min(d[i], d[i - Columns] + 1);
        }

        for (var r = Rows - 1; r >= 0; r--)
        for (var c = Columns - 1; c >= 0; c--)
        {
            var i = (r * Columns) + c;
            if (c < Columns - 1) d[i] = MathF.Min(d[i], d[i + 1] + 1);
            if (r < Rows - 1) d[i] = MathF.Min(d[i], d[i + Columns] + 1);
        }

        return d;
    }

    // every peak shades the rock in front of it, straight down the picture, wherever the sun is
    private float[] PeakShade(float[] heights)
    {
        var shade = new float[heights.Length];
        var drop = MathF.Tan(MathF.PI / 3) / CellsPerMetre * 1.5557f;
        Parallel.For(0, Columns, c =>
        {
            var line = float.MinValue;
            for (var r = 0; r < Rows; r++)
            {
                var i = (r * Columns) + c;
                shade[i] = Math.Clamp((line - heights[i]) / 0.25f, 0, 1);
                line = MathF.Max(line - drop, heights[i]);
            }
        });
        return Blur(shade, 0.04f);
    }

    private float At(float[] values, float x, float y) => values[(Math.Clamp((int) y, 0, Rows - 1) * Columns) + Math.Clamp((int) x, 0, Columns - 1)];

    private float[] Blur(float[] values, float metres) => TerrainBlur.Blur(values, Columns, Rows, metres * CellsPerMetre);

    #endregion

    private readonly record struct Cone(float X, float Y, float Radius, float ScaleY, float ScaleX, float Low, float High, float Round);
}
