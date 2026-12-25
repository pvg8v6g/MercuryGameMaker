namespace GameLibrary.Terrain;

/// <summary>
/// Random numbers and soft noise worked out from a position, never from a running sequence. The same spot always gives
/// the same answer, so painting in one place never changes the rock anywhere else.
/// </summary>
internal static class TerrainNoise
{
    // the smooth curve's share of a random grid that is left after blending, brought back to a spread of 1
    private const float Spread = 1 / 0.4794f;

    public static float Random(int seed, int layer, int x, int y)
    {
        unchecked
        {
            var h = ((uint) seed * 0x9E3779B1u) ^ ((uint) layer * 0x85EBCA77u) ^ ((uint) x * 0xC2B2AE3Du) ^ ((uint) y * 0x27D4EB2Fu);
            h ^= h >> 15;
            h *= 0x2C1B3C6Du;
            h ^= h >> 12;
            h *= 0x297A2D39u;
            h ^= h >> 15;
            return (h >> 8) * (1.0f / 16777216.0f);
        }
    }

    // close to a bell curve with a spread of 1
    private static float Bell(int seed, int layer, int x, int y)
    {
        var sum = Random(seed, layer, x, y) + Random(seed, layer + 7919, x, y) + Random(seed, layer + 15838, x, y);
        return (sum - 1.5f) * 2.0f;
    }

    // soft noise with a spread of about 1. Scale is the size of its shapes, in the same units as x and y
    public static float Soft(int seed, int layer, float x, float y, float scale)
    {
        var cell = scale * 0.693f;
        x /= cell;
        y /= cell;
        var fx = MathF.Floor(x);
        var fy = MathF.Floor(y);
        Span<float> wx = stackalloc float[4];
        Span<float> wy = stackalloc float[4];
        Weights(x - fx, wx);
        Weights(y - fy, wy);

        var sum = 0.0f;
        for (var j = 0; j < 4; j++)
        {
            var row = 0.0f;
            for (var i = 0; i < 4; i++) row += wx[i] * Bell(seed, layer, (int) fx + i - 1, (int) fy + j - 1);
            sum += row * wy[j];
        }

        return sum * Spread;
    }

    // several sizes of it added up, each half the size and half the strength of the one before
    public static float Layered(int seed, int layer, float x, float y, float scale, int octaves)
    {
        var sum = 0.0f;
        var total = 0.0f;
        var strength = 1.0f;
        for (var o = 0; o < octaves; o++)
        {
            sum += Soft(seed, layer + (o * 31), x, y, scale) * strength;
            total += strength;
            strength *= 0.5f;
            scale *= 0.5f;
        }

        return sum / total;
    }

    private static void Weights(float t, Span<float> w)
    {
        var u = 1 - t;
        w[0] = u * u * u / 6;
        w[1] = ((3 * t * t * t) - (6 * t * t) + 4) / 6;
        w[2] = ((3 * u * u * u) - (6 * u * u) + 4) / 6;
        w[3] = t * t * t / 6;
    }
}
