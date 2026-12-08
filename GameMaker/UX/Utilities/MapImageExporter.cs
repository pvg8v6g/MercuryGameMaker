using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;
using MercuryLibrary.Attributes;
using MercuryLibrary.Extensions;
using MercuryLibrary.ImageComponents;
using Microsoft.UI;
using Windows.Foundation;

namespace GameMaker.UX.Utilities;

/// <summary>
/// Draws a map the way the editor shows it, at its full size in map pixels (a 21 tile map is 1008 x 1008), and saves
/// it as a PNG: the map images and environments with their opacity and blend, the characters and props sorted
/// where they stand. Meant for painting light and glow over in an image editor.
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

            foreach (var (picture, world, opacity) in sprites)
            {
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
}
