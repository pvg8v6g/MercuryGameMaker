using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;
using MercuryLibrary.Attributes;
using MercuryLibrary.CanvasComponents;
using MercuryLibrary.Extensions;
using MercuryLibrary.ImageComponents;
using Microsoft.UI;
using Windows.Foundation;

namespace GameMaker.UX.Utilities;

/// <summary>
/// Draws a map the way the editor shows it, at its full size in map pixels (a 21 tile map is 1008 x 1008), and saves
/// it as a PNG: the map images and environments with their opacity and blend, the characters and props sorted
/// where they stand, and the water, waterfalls and mist drawn just as the canvas draws them. Meant for painting light and
/// glow over in an image editor.
/// </summary>
public static class MapImageExporter
{
    #region Methods

    public static async Task Export(IEnumerable<(PictureBox Picture, Point World, float Opacity)> sprites, int width, int height, string path)
    {
        var device = CanvasDevice.GetSharedDevice();
        var bitmaps = new Dictionary<string, CanvasBitmap>();
        var scene = new CanvasRenderTarget(device, width, height, 96);
        try
        {
            using (var ds = scene.CreateDrawingSession()) ds.Clear(Colors.Transparent);

            var placed = sprites.ToList();
            var drawn = placed.Where(x => IsDrawn(x.Picture)).ToList();
            Settle(device, drawn, width, height);

            foreach (var (picture, world, opacity) in placed)
            {
                // the water, waterfalls and mist draw themselves over everything so far, as on the canvas
                if (IsDrawn(picture))
                {
                    Place(picture, world);
                    SceneDrawing.Draw(picture, scene, scene, Seconds);
                    continue;
                }

                if (string.IsNullOrEmpty(picture.ImagePath) || !File.Exists(picture.ImagePath)) continue;
                if (!bitmaps.TryGetValue(picture.ImagePath, out var bitmap))
                {
                    // read at 96 dpi so one image pixel is one map pixel whatever the file says
                    bitmap = await CanvasBitmap.LoadAsync(device, picture.ImagePath, 96);
                    bitmaps[picture.ImagePath] = bitmap;
                }

                var source = picture.Viewport ?? new Rect(0, 0, bitmap.SizeInPixels.Width, bitmap.SizeInPixels.Height);
                var target = new Rect(world.X, world.Y, source.Width, source.Height);
                var blend = picture.BlendMode?.GetAttribute<BlendModeAttribute>()?.BlendMode;
                if (blend is null)
                {
                    using var ds = scene.CreateDrawingSession();
                    ds.DrawImage(bitmap, target, source, opacity);
                    continue;
                }

                // blended against everything drawn so far, the same as the game's canvas
                using var foreground = new CanvasRenderTarget(device, width, height, 96);
                using (var ds = foreground.CreateDrawingSession())
                {
                    ds.Clear(Colors.Transparent);
                    ds.DrawImage(bitmap, target, source, opacity);
                }

                using var effect = new BlendEffect { Background = scene, Foreground = foreground, Mode = blend.Value };
                var blended = new CanvasRenderTarget(device, width, height, 96);
                using (var ds = blended.CreateDrawingSession())
                {
                    ds.Clear(Colors.Transparent);
                    ds.DrawImage(effect);
                }

                scene.Dispose();
                scene = blended;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await scene.SaveAsync(path, CanvasBitmapFileFormat.Png);
        }
        finally
        {
            scene.Dispose();
            foreach (var bitmap in bitmaps.Values) bitmap.Dispose();
        }
    }

    #endregion

    #region Private Methods

    // the pictures drawn from code rather than from an image file
    private static bool IsDrawn(PictureBox picture) => picture is Water or Waterfall or WaterSpray or Fog or Smoke or Lightning;

    // drawn pictures are placed on the map with no camera, at full size
    private static void Place(PictureBox picture, Point world)
    {
        picture.X = (int) Math.Round(world.X);
        picture.Y = (int) Math.Round(world.Y);
    }

    // the waves a waterfall stirs up build over time, so the drawn pictures run for a few seconds on a scratch image
    // first, the same as the editor has been running them, and the saved image catches them mid flow
    private static void Settle(CanvasDevice device, List<(PictureBox Picture, Point World, float Opacity)> drawn, int width, int height)
    {
        if (drawn.Count == 0) return;

        using var scratch = new CanvasRenderTarget(device, width, height, 96);
        for (var frame = SettleFrames; frame > 0; frame--)
        {
            using (var ds = scratch.CreateDrawingSession()) ds.Clear(Colors.Transparent);
            foreach (var (picture, world, _) in drawn)
            {
                Place(picture, world);
                SceneDrawing.Draw(picture, scratch, scratch, Seconds - (frame / FramesPerSecond));
            }
        }
    }

    #endregion

    #region Constants

    // the moment on the canvas clock the image shows, long enough in for the mist to be rising all along the foot
    private const double Seconds = 10.0;

    private const double FramesPerSecond = 30.0;

    private const int SettleFrames = 90;

    #endregion
}
