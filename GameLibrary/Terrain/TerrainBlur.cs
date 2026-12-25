namespace GameLibrary.Terrain;

/// <summary>
/// A soft (bell shaped) blur. The picture's edges carry on past it.
/// </summary>
internal static class TerrainBlur
{
    // past this it's three running averages, which take the same time however wide they are and look the same
    private const float Direct = 6.0f;

    public static float[] Blur(float[] values, int width, int height, float sigma)
    {
        if (sigma < 0.2f) return (float[]) values.Clone();

        var across = new float[values.Length];
        Parallel.For(0, height, y => Line(values, across, y * width, 1, width, sigma));
        var result = new float[values.Length];
        Parallel.For(0, width, x => Line(across, result, x, width, height, sigma));
        return result;
    }

    private static void Line(float[] from, float[] to, int start, int stride, int count, float sigma)
    {
        var line = new float[count];
        for (var i = 0; i < count; i++) line[i] = from[start + (i * stride)];
        line = sigma <= Direct ? Bell(line, sigma) : Average(Average(Average(line, sigma), sigma), sigma);
        for (var i = 0; i < count; i++) to[start + (i * stride)] = line[i];
    }

    private static float[] Bell(float[] line, float sigma)
    {
        var reach = (int) MathF.Ceiling(sigma * 3);
        var weights = new float[(reach * 2) + 1];
        for (var k = -reach; k <= reach; k++) weights[k + reach] = MathF.Exp(-0.5f * k * k / (sigma * sigma));
        var total = weights.Sum();
        var result = new float[line.Length];
        for (var i = 0; i < line.Length; i++)
        {
            var sum = 0.0f;
            for (var k = -reach; k <= reach; k++) sum += line[Math.Clamp(i + k, 0, line.Length - 1)] * weights[k + reach];
            result[i] = sum / total;
        }

        return result;
    }

    private static float[] Average(float[] line, float sigma)
    {
        var reach = Math.Max(1, (int) MathF.Round((MathF.Sqrt((4 * sigma * sigma) + 1) - 1) / 2));
        var size = (reach * 2) + 1;
        var result = new float[line.Length];
        var last = line.Length - 1;
        var sum = 0.0;
        for (var k = -reach; k <= reach; k++) sum += line[Math.Clamp(k, 0, last)];
        for (var i = 0; i < line.Length; i++)
        {
            result[i] = (float) (sum / size);
            sum += line[Math.Min(i + reach + 1, last)] - (double) line[Math.Clamp(i - reach, 0, last)];
        }

        return result;
    }
}
