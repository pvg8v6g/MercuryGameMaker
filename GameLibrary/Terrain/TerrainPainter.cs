namespace GameLibrary.Terrain;

/// <summary>
/// Draws a terrain's shape as map art. The camera has no perspective: a point shows on its own row of the map, lifted by
/// its height, so every column of the picture is drawn on its own by walking up the map and keeping what isn't hidden by
/// something in front of it. That needs no 3D engine and very little memory.
/// </summary>
public static class TerrainPainter
{
    #region Constants

    // each pixel is this many samples across and down
    private const int Samples = 2;

    // the ground is stretched away from the camera so tiles stay square on the screen
    private const float Stretch = 1.5557f;

    // where the sun is: from the west, high up
    private const float SunX = -0.5266f, SunY = -0.1120f, SunZ = 0.8428f;

    // the grass blades up the foot of the rock, the fade behind them and the shade above (map pixels)
    private const float BladeLength = 8, FootFade = 5, FootShade = 60, LipLength = 7;

    private const float GroundShadeReach = 28, GroundShadeStrength = 0.5f;

    #endregion

    #region Methods

    /// <summary>
    /// Draws the terrain. The ground is the map's own ground picture (repeated when it's smaller): its grass hangs over the
    /// top of the walls. The painting says which of the rocks stands where. A map with no ground picture gets bare rock.
    /// </summary>
    public static TerrainPicture Paint(TerrainPainting painting, TerrainShape shape, TerrainLook look, IReadOnlyList<TerrainRock> rocks,
        byte[]? ground, int groundWidth, int groundHeight)
    {
        var width = painting.Width;
        var height = painting.Height;
        var picture = new TerrainPicture(width, height);
        var colour = new float[width * height * 3];
        var cover = new float[width * height];
        var shares = Shares(painting, shape, look, rocks);
        Parallel.For(0, width, () => new Column(height), (x, _, column) =>
        {
            for (var s = 0; s < Samples; s++)
            {
                Trace(shape, look, x + ((s + 0.5f) / Samples), column);
                for (var y = 0; y < height * Samples; y++)
                {
                    var row = column.Ground[y];
                    var pixel = ((y / Samples) * width) + x;
                    if (s == 0 && y % Samples == 0) picture.Levels[pixel] = column.Height[y] / TerrainLook.LevelHeight;
                    var amount = Shade(painting, shape, look, shares, x + ((s + 0.5f) / Samples), row, column.Height[y], out var r, out var g, out var b);
                    if (amount <= 0) continue;

                    cover[pixel] += amount;
                    colour[pixel * 3] += r * amount;
                    colour[(pixel * 3) + 1] += g * amount;
                    colour[(pixel * 3) + 2] += b * amount;
                }
            }

            return column;
        }, _ => { });

        for (var i = 0; i < cover.Length; i++)
        {
            if (cover[i] <= 0) continue;
            for (var k = 0; k < 3; k++) colour[(i * 3) + k] = TerrainTexture.ToScreen(colour[(i * 3) + k] / cover[i]) * 255;
            cover[i] /= Samples * Samples;
        }

        Finish(painting, look, picture, colour, cover, ground, groundWidth, groundHeight);
        return picture;
    }

    #endregion

    #region Private Methods

    // up the map from the south: each stretch of ground fills the rows it rises over, unless something nearer already has
    private static void Trace(TerrainShape shape, TerrainLook look, float x, Column column)
    {
        var rowsPerMetre = look.RowsPerLevel / TerrainLook.LevelHeight;
        var gx = (x + TerrainShape.Left) / TerrainShape.Step;
        var c = Math.Clamp((int) gx, 0, shape.Columns - 2);
        var fx = gx - c;
        var count = column.Ground.Length;
        var top = count;
        var lastRow = 0.0f;
        var lastHeight = 0.0f;
        var lastShown = float.MaxValue;
        for (var r = shape.Rows - 1; r >= 0; r--)
        {
            var i = (r * shape.Columns) + c;
            var h = shape.Heights[i] + ((shape.Heights[i + 1] - shape.Heights[i]) * fx);
            var row = (float) ((r * TerrainShape.Step) - TerrainShape.Top);
            var shown = (row - (h * rowsPerMetre)) * Samples;
            if (shown < top)
            {
                var first = Math.Max(0, (int) MathF.Ceiling(shown - 0.5f));
                for (var y = top - 1; y >= first; y--)
                {
                    var t = lastShown >= float.MaxValue || lastShown <= shown ? 1 : Math.Clamp((lastShown - (y + 0.5f)) / (lastShown - shown), 0, 1);
                    column.Ground[y] = lastRow + ((row - lastRow) * t);
                    column.Height[y] = lastHeight + ((h - lastHeight) * t);
                }

                top = Math.Min(top, first);
                if (top == 0) return;
            }

            lastRow = row;
            lastHeight = h;
            lastShown = shown;
        }

        for (var y = 0; y < top; y++)
        {
            column.Ground[y] = lastRow;
            column.Height[y] = lastHeight;
        }
    }

    // the rocks that are used, each with how much of the rock at every spot is it. They wander into each other where they
    // meet, so there's no straight line between them
    private static (TerrainRock Rock, float[]? Share)[] Shares(TerrainPainting painting, TerrainShape shape, TerrainLook look, IReadOnlyList<TerrainRock> rocks)
    {
        var used = painting.Rocks.Distinct().Order().ToArray();
        if (used.Length == 1) return [(rocks[used[0]], null)];

        const float wander = 0.35f * TerrainLook.PixelsPerMetre;
        var shares = used.Select(_ => new float[shape.Columns * shape.Rows]).ToArray();
        Parallel.For(0, shape.Rows, r =>
        {
            for (var c = 0; c < shape.Columns; c++)
            {
                var px = (c * TerrainShape.Step) - TerrainShape.Left;
                var py = (r * TerrainShape.Step) - TerrainShape.Top;
                var x = (px + painting.OriginX) / TerrainLook.PixelsPerMetre;
                var y = (py + painting.OriginY) / TerrainLook.PixelsPerMetre;
                var from = painting.Index(px + (int) MathF.Round(TerrainNoise.Layered(look.Seed, 6, x, y, 1.2f, 3) * wander),
                    py + (int) MathF.Round(TerrainNoise.Layered(look.Seed, 7, x, y, 1.2f, 3) * wander));
                shares[Array.IndexOf(used, painting.Rocks[from])][(r * shape.Columns) + c] = 1;
            }
        });
        const float soft = 0.1f * TerrainLook.PixelsPerMetre / TerrainShape.Step;
        return [.. used.Select((x, i) => (rocks[x], (float[]?) TerrainBlur.Blur(shares[i], shape.Columns, shape.Rows, soft)))];
    }

    // the rock's colour at a spot, and how much of it is rock
    private static float Shade(TerrainPainting painting, TerrainShape shape, TerrainLook look, (TerrainRock Rock, float[]? Share)[] rocks,
        float x, float row, float h, out float red, out float green, out float blue)
    {
        red = green = blue = 0;
        var gx = (x + TerrainShape.Left) / TerrainShape.Step;
        var gy = (row + TerrainShape.Top) / TerrainShape.Step;
        var (nx, ny, nz) = Facing(shape, gx, gy);
        var amount = MathF.Max(Math.Clamp((Read(shape.Rock, shape, gx, gy) - 0.35f) / 0.15f, 0, 1), Math.Clamp((0.72f - nz) / 0.1f, 0, 1));
        if (amount <= 0) return 0;

        // the texture seen from the front or from the side, whichever way the rock faces, never from above: slabs stay upright
        var worldX = (x + painting.OriginX) / TerrainLook.PixelsPerMetre;
        var worldY = -(row + painting.OriginY) / TerrainLook.PixelsPerMetre;
        var side = Math.Clamp(((MathF.Abs(nx) / (MathF.Abs(nx) + MathF.Abs(ny) + 0.0001f)) - 0.4f) / 0.2f, 0, 1);
        var v = -h / look.TextureSize;
        var patch = 0.0f;
        if (Array.Exists(rocks, x => x.Rock.Patches is not null))
        {
            var spread = TerrainNoise.Layered(look.Seed, 300, worldX + (worldY * 0.35f), h - (worldY * 0.8f), look.PatchSize, 4);
            patch = Math.Clamp((spread - (1.45f - (look.PatchAmount * 3))) / 0.3f, 0, 1);
        }

        var front = Mix(rocks, shape, gx, gy, patch, worldX / look.TextureSize, v, look);
        var turned = Mix(rocks, shape, gx, gy, patch, worldY / look.TextureSize, v, look);
        red = front.Colour.R + ((turned.Colour.R - front.Colour.R) * side);
        green = front.Colour.G + ((turned.Colour.G - front.Colour.G) * side);
        blue = front.Colour.B + ((turned.Colour.B - front.Colour.B) * side);

        // the cracks in the texture catch the light like real ones
        const float depth = 0.08f;
        var gradX = front.Du * (1 - side) / look.TextureSize;
        var gradY = turned.Du * side / look.TextureSize / Stretch;
        var gradZ = -(front.Dv + ((turned.Dv - front.Dv) * side)) / look.TextureSize;
        var along = (gradX * nx) + (gradY * ny) + (gradZ * nz);
        var bx = nx - (depth * (gradX - (along * nx)));
        var by = ny - (depth * (gradY - (along * ny)));
        var bz = nz - (depth * (gradZ - (along * nz)));
        var length = MathF.Sqrt((bx * bx) + (by * by) + (bz * bz));
        const float strength = 0.55f;
        bx = nx + (((bx / length) - nx) * strength);
        by = ny + (((by / length) - ny) * strength);
        bz = nz + (((bz / length) - nz) * strength);
        length = MathF.Sqrt((bx * bx) + (by * by) + (bz * bz));

        var light = Tone(((((bx * SunX) + (by * SunY) + (bz * SunZ)) / length) * 0.5f) + 0.5f);
        light *= 1 - (0.5f * Math.Clamp(Read(shape.Shade, shape, gx, gy), 0, 1));
        red *= light;
        green *= light;
        blue *= light;
        var grey = (red + green + blue) / 3;
        red = MathF.Max(0, grey + ((red - grey) * 1.15f));
        green = MathF.Max(0, grey + ((green - grey) * 1.15f));
        blue = MathF.Max(0, grey + ((blue - grey) * 1.15f));
        return amount;
    }

    // the rock at a spot, or a little of each where two meet
    private static ((float R, float G, float B) Colour, float Du, float Dv) Mix((TerrainRock Rock, float[]? Share)[] rocks, TerrainShape shape, float gx, float gy,
        float patch, float u, float v, TerrainLook look)
    {
        var pixels = look.TextureSize * TerrainLook.PixelsPerMetre * Samples;
        if (rocks.Length == 1) return Look(rocks[0].Rock.Texture, rocks[0].Rock.Patches, patch, u, v, rocks[0].Rock.Texture.SizeFor(pixels));

        var (red, green, blue, du, dv, total) = (0.0f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f);
        foreach (var (rock, share) in rocks)
        {
            var amount = Read(share!, shape, gx, gy);
            if (amount <= 0.001f) continue;

            var one = Look(rock.Texture, rock.Patches, patch, u, v, rock.Texture.SizeFor(pixels));
            red += one.Colour.R * amount;
            green += one.Colour.G * amount;
            blue += one.Colour.B * amount;
            du += one.Du * amount;
            dv += one.Dv * amount;
            total += amount;
        }

        return ((red / total, green / total, blue / total), du / total, dv / total);
    }

    private static ((float R, float G, float B) Colour, float Du, float Dv) Look(TerrainTexture rock, TerrainTexture? patches, float patch, float u, float v, int size)
    {
        const float step = 1 / 256.0f;
        var colour = rock.At(u, v, size);
        var du = (TerrainTexture.Brightness(rock.At(u + step, v, size)) - TerrainTexture.Brightness(rock.At(u - step, v, size))) / (2 * step);
        var dv = (TerrainTexture.Brightness(rock.At(u, v + step, size)) - TerrainTexture.Brightness(rock.At(u, v - step, size))) / (2 * step);
        if (patches is null || patch <= 0) return (colour, du, dv);

        var other = patches.At(u, v, Math.Max(0, size));
        return ((colour.R + ((other.R - colour.R) * patch), colour.G + ((other.G - colour.G) * patch), colour.B + ((other.B - colour.B) * patch)), du, dv);
    }

    // how bright the rock is by how much it faces the sun (0 away, 1 straight at it)
    private static float Tone(float facing) => facing switch
    {
        < 0.35f => 0.22f + (0.14f * (facing / 0.35f)),
        < 0.55f => 0.36f + (0.49f * ((facing - 0.35f) / 0.2f)),
        < 0.80f => 0.85f + (0.30f * ((facing - 0.55f) / 0.25f)),
        _ => 1.15f
    };

    private static (float X, float Y, float Z) Facing(TerrainShape shape, float gx, float gy)
    {
        const float cell = TerrainShape.Step / TerrainLook.PixelsPerMetre;
        var dx = (Read(shape.Heights, shape, gx + 1, gy) - Read(shape.Heights, shape, gx - 1, gy)) / (2 * cell);
        var dy = -(Read(shape.Heights, shape, gx, gy + 1) - Read(shape.Heights, shape, gx, gy - 1)) / (2 * cell * Stretch);
        var length = MathF.Sqrt((dx * dx) + (dy * dy) + 1);
        return (-dx / length, -dy / length, 1 / length);
    }

    private static float Read(float[] values, TerrainShape shape, float gx, float gy)
    {
        gx = Math.Clamp(gx, 0, shape.Columns - 1.001f);
        gy = Math.Clamp(gy, 0, shape.Rows - 1.001f);
        var c = (int) gx;
        var r = (int) gy;
        var fx = gx - c;
        var fy = gy - r;
        var i = (r * shape.Columns) + c;
        var top = values[i] + ((values[i + 1] - values[i]) * fx);
        var bottom = values[i + shape.Columns] + ((values[i + shape.Columns + 1] - values[i + shape.Columns]) * fx);
        return top + ((bottom - top) * fy);
    }

    // where rock meets ground: blades of grass up its foot, grass hanging over the top of a wall, shade under both
    private static void Finish(TerrainPainting painting, TerrainLook look, TerrainPicture picture, float[] colour, float[] cover, byte[]? ground, int groundWidth, int groundHeight)
    {
        var width = picture.Width;
        var height = picture.Height;
        var shade = new float[width * height];
        var drops = new float[width * height];
        Parallel.For(0, width, x =>
        {
            var world = x + painting.OriginX;
            var foot = Blade(look.Seed, 400, world, BladeLength, 2.2f);
            var lip = Blade(look.Seed, 410, world, LipLength, 1.8f) + 1.5f;
            var reach = GroundShadeReach + ((Blade(look.Seed, 420, world - 1, 11, 1.5f) + Blade(look.Seed, 420, world, 11, 1.5f) + Blade(look.Seed, 420, world + 1, 11, 1.5f)) / 3);
            var y = 0;
            while (y < height)
            {
                var i = (y * width) + x;
                if (cover[i] <= 0.5f)
                {
                    // the soft edge of the rock's top is kept, its foot fades out in blades instead
                    if (y + 1 < height && cover[i + width] > 0.5f) Write(picture.Rock, i, colour, cover[i]);

                    // a drop facing away from the camera: nothing shows of it but this line, which says you can't walk off here
                    if (y > 0 && picture.Levels[i] - picture.Levels[i - width] > 0.2f && cover[i - width] <= 0.5f)
                    {
                        ReadOnlySpan<float> line = [0.28f, 0.45f, 0.32f, 0.21f, 0.13f, 0.06f];
                        for (var k = 0; k < line.Length && y + k < height; k++) drops[i + (k * width)] = MathF.Max(drops[i + (k * width)], line[k]);
                    }

                    y++;
                    continue;
                }

                // one run of rock down this column, from its top to its foot
                var end = y;
                while (end < height && cover[(end * width) + x] > 0.5f) end++;
                var above = Math.Max(0, y - 3);
                var tallest = float.MinValue;
                for (var k = y; k < Math.Min(end, y + 24); k++) tallest = MathF.Max(tallest, picture.Levels[(k * width) + x]);
                var before = picture.Levels[(above * width) + x];
                var below = picture.Levels[(Math.Min(height - 1, end + 2) * width) + x];

                // only a ledge has grass on top: as high as the rock under it and well above the ground at its foot
                var ledge = ground is not null && y > 0 && before >= tallest - 0.1f && before >= below + 0.3f;

                // the grass covers a ledge's edge completely
                if (ledge) picture.Rock[((((y - 1) * width) + x) * 4) + 3] = 0;
                for (var k = y; k < end; k++)
                {
                    var p = (k * width) + x;
                    var toFoot = end >= height ? 1000.0f : end - k;
                    var fromTop = k - y + 1.0f;
                    var dark = Smooth(toFoot / FootShade);
                    var strength = 0.45f + (0.55f * dark);
                    if (ledge) strength *= 0.5f + (0.5f * Smooth((fromTop - lip) / (LipLength * 4)));
                    for (var n = 0; n < 3; n++) colour[(p * 3) + n] *= strength;

                    // the last of the rock takes on a little of the ground's colour
                    var stain = ground is null ? 0 : 0.75f * MathF.Pow(Math.Clamp(1 - (toFoot / (12 + (foot * 0.6f))), 0, 1), 1.3f);
                    if (ground is not null && stain > 0)
                    {
                        var from = GroundAt(k, x);
                        for (var n = 0; n < 3; n++) colour[(p * 3) + n] += ((ground[from + n] * 0.6f) - colour[(p * 3) + n]) * stain;
                    }

                    if (ledge && ground is not null && fromTop <= lip)
                    {
                        var hang = GroundAt(above, x);
                        for (var n = 0; n < 3; n++) colour[(p * 3) + n] = ground[hang + n] * (1 - (0.25f * fromTop / lip));
                    }

                    Write(picture.Rock, p, colour, cover[p] * Math.Clamp((toFoot - foot) / FootFade, 0, 1));

                    // the ground's shade carries on under the blades
                    if (toFoot < foot + FootFade + 2) shade[p] = 1;
                }

                for (var k = end; k < Math.Min(height, end + (int) reach) && cover[(k * width) + x] <= 0.5f; k++)
                {
                    var p = (k * width) + x;
                    shade[p] = MathF.Max(shade[p], MathF.Pow(1 - ((k - end) / reach), 1.6f));
                }

                y = end;
            }
        });

        var softened = TerrainBlur.Blur(shade, width, height, 1.0f);
        for (var i = 0; i < softened.Length; i++)
        {
            picture.Shade[i * 4] = 17;
            picture.Shade[(i * 4) + 1] = 46;
            picture.Shade[(i * 4) + 2] = 6;
            picture.Shade[(i * 4) + 3] = (byte) Math.Clamp(MathF.Max(softened[i] * GroundShadeStrength, drops[i]) * 255, 0, 255);
        }

        return;

        int GroundAt(int y, int x) => (((y % groundHeight) * groundWidth) + (x % groundWidth)) * 4;
    }

    private static void Write(byte[] target, int pixel, float[] colour, float alpha)
    {
        for (var k = 0; k < 3; k++) target[(pixel * 4) + k] = (byte) Math.Clamp(colour[(pixel * 3) + k], 0, 255);
        target[(pixel * 4) + 3] = (byte) Math.Clamp(alpha * 255, 0, 255);
    }

    // mostly short, a few tall
    private static float Blade(int seed, int layer, int x, float length, float power)
    {
        var blade = MathF.Pow(TerrainNoise.Random(seed, layer, x, 0), power) * length;
        return TerrainNoise.Random(seed, layer + 1, x, 0) < 0.09f ? blade + (length * 0.75f * TerrainNoise.Random(seed, layer + 2, x, 0)) : blade;
    }

    private static float Smooth(float t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - (2 * t));
    }

    #endregion

    // what shows down one column: the map row each sample stands on and its height
    private sealed class Column(int height)
    {
        public float[] Ground { get; } = new float[height * Samples];

        public float[] Height { get; } = new float[height * Samples];
    }
}
