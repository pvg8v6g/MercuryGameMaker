using Windows.Graphics.Imaging;
using Windows.Storage;
using GameLibrary.Enumerations;
using GameLibrary.Models.GameMaps;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Location;

namespace GameEngine.Scenes;

/// <summary>
/// The map's cast shadows (Graphics\Maps\Shadow\map{id}.png): a picture laid on the ground under everyone, whose
/// alpha is how deep the shadow is. Drawing it under the characters is only half of it: a character standing in a
/// shadow has to be darker too, and only once their FEET are in it (walking up to a cliff shadow from below, the
/// head overlaps it on screen long before the character is in it). So the alpha is kept here, and characters read
/// it at their feet each update.
/// </summary>
public class MapShadow(IGameDataService gameDataService, ILocationService locationService)
{
    #region Constants

    // exposure (in stops) a character gets standing in a fully opaque shadow. The shadow picture itself is drawn
    // at about half opacity, which reads as roughly half a stop darker on the ground
    private const double FullShadowExposure = -1.0;

    #endregion

    #region Fields

    // swapped whole, the game loop reads it while a map change loads the next one
    private ShadowPixels? _pixels;

    #endregion

    #region Methods

    // reads the map's shadow picture, a map without one has no shadows
    public async Task Load(GameMap map)
    {
        var path = new MapLayer(MapLayerType.Shadow).ImagePath(locationService.GraphicsDirectory!, map.Id);
        if (!File.Exists(path))
        {
            _pixels = null;
            return;
        }

        var file = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(path));
        using var stream = await file.OpenReadAsync();
        var decoder = await BitmapDecoder.CreateAsync(stream);
        var data = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Straight, new BitmapTransform(),
            ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
        var bgra = data.DetachPixelData();
        var alpha = new byte[bgra.Length / 4];
        for (var i = 0; i < alpha.Length; i++) alpha[i] = bgra[(i * 4) + 3];

        var option = map.LayerOptions.FirstOrDefault(x => x.Type == MapLayerType.Shadow);
        var opacity = option?.Opacity ?? MapLayer.Defaults(MapLayerType.Shadow).Opacity;
        _pixels = new ShadowPixels(alpha, (int) decoder.PixelWidth, (int) decoder.PixelHeight, opacity);
    }

    // the exposure for a character whose feet cover this strip (screen pixels: left edge, ground line, width).
    // The shadow is averaged over a few pixels around the feet, so walking in and out of it dims gradually
    public float Exposure(double left, double feetY, double width)
    {
        if (_pixels is not { } pixels) return 0f;

        var scale = gameDataService.ScaleFactor;
        var x0 = (int) Math.Floor((left + (width * 0.3)) / scale);
        var x1 = (int) Math.Ceiling((left + (width * 0.7)) / scale);
        var y1 = (int) Math.Floor(feetY / scale);
        var y0 = y1 - 4;

        var total = 0;
        var count = 0;
        for (var y = y0; y <= y1; y++)
        {
            if (y < 0 || y >= pixels.Height) continue;
            for (var x = x0; x <= x1; x++)
            {
                if (x < 0 || x >= pixels.Width) continue;
                total += pixels.Alpha[(y * pixels.Width) + x];
                count++;
            }
        }

        if (count == 0 || total == 0) return 0f;

        // the stored alpha is the drawn opacity; full shadow on the ground is about half opacity
        var depth = Math.Clamp(total / (count * 255.0) * pixels.Opacity * 2.0, 0.0, 1.0);
        return (float) (depth * FullShadowExposure);
    }

    #endregion

    #region Types

    private sealed record ShadowPixels(byte[] Alpha, int Width, int Height, double Opacity);

    #endregion
}
