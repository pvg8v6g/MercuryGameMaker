namespace GameLibrary.Terrain;

/// <summary>
/// A picture that repeats, kept at every size from full down to one pixel so it stays clean when it's drawn small.
/// Colours are kept as light (not as screen colours), which is how they have to be mixed and shaded.
/// </summary>
public sealed class TerrainTexture
{
    private readonly List<(int Width, int Height, float[] Pixels)> _sizes = [];

    // four bytes a pixel: red, green, blue, alpha
    public TerrainTexture(byte[] rgba, int width, int height)
    {
        var pixels = new float[width * height * 3];
        for (var i = 0; i < width * height; i++)
        for (var k = 0; k < 3; k++)
            pixels[(i * 3) + k] = ToLight(rgba[(i * 4) + k] / 255.0f);
        _sizes.Add((width, height, pixels));
        while (width > 1 && height > 1)
        {
            var (w, h, from) = _sizes[^1];
            width = w / 2;
            height = h / 2;
            var to = new float[width * height * 3];
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            for (var k = 0; k < 3; k++)
            {
                var a = (((y * 2 * w) + (x * 2)) * 3) + k;
                to[(((y * width) + x) * 3) + k] = (from[a] + from[a + 3] + from[a + (w * 3)] + from[a + (w * 3) + 3]) / 4;
            }

            _sizes.Add((width, height, to));
        }
    }

    // the size whose repeat is about this many pixels
    public int SizeFor(float pixels)
    {
        var size = 0;
        while (size < _sizes.Count - 1 && _sizes[size + 1].Width >= pixels) size++;
        return size;
    }

    // u and v count repeats
    public (float R, float G, float B) At(float u, float v, int size)
    {
        var (w, h, pixels) = _sizes[size];
        var x = ((u - MathF.Floor(u)) * w) - 0.5f;
        var y = ((v - MathF.Floor(v)) * h) - 0.5f;
        var x0 = (int) MathF.Floor(x);
        var y0 = (int) MathF.Floor(y);
        var fx = x - x0;
        var fy = y - y0;
        var left = ((x0 % w) + w) % w;
        var right = (left + 1) % w;
        var top = (((y0 % h) + h) % h) * w;
        var bottom = ((((y0 % h) + h) % h) + 1) % h * w;
        var a = (top + left) * 3;
        var b = (top + right) * 3;
        var c = (bottom + left) * 3;
        var d = (bottom + right) * 3;
        var wa = (1 - fx) * (1 - fy);
        var wb = fx * (1 - fy);
        var wc = (1 - fx) * fy;
        var wd = fx * fy;
        return ((pixels[a] * wa) + (pixels[b] * wb) + (pixels[c] * wc) + (pixels[d] * wd),
            (pixels[a + 1] * wa) + (pixels[b + 1] * wb) + (pixels[c + 1] * wc) + (pixels[d + 1] * wd),
            (pixels[a + 2] * wa) + (pixels[b + 2] * wb) + (pixels[c + 2] * wc) + (pixels[d + 2] * wd));
    }

    public static float Brightness((float R, float G, float B) c) => (c.R * 0.2126f) + (c.G * 0.7152f) + (c.B * 0.0722f);

    public static float ToLight(float c) => c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);

    public static float ToScreen(float c) => c <= 0.0031308f ? MathF.Max(0, c) * 12.92f : (1.055f * MathF.Pow(MathF.Min(1, c), 1 / 2.4f)) - 0.055f;
}
