using System.Text.Json;

namespace GameLibrary.Utilities;

/// <summary>
/// The water a prop can hold, rendered with its picture: Graphics\Props\Data\{name}_water.png says pixel by pixel where
/// water shows and between which heights, and {name}_water.json gives the heights of the floor (empty) and the spill
/// line (full), in the picture's pixels above its base.
/// </summary>
public sealed record PropWaterData(string ImagePath, float Floor, float Spill)
{
    // the data images sit in a folder of their own, so the picture lists never show them
    public static string Folder(string propsFolder) => Path.Combine(propsFolder, "Data");

    // the water data for a prop picture, none when the picture has no water image
    public static PropWaterData? Load(string propsFolder, string imageName)
    {
        var stem = Path.GetFileNameWithoutExtension(imageName);
        var image = Path.Combine(Folder(propsFolder), $"{stem}_water.png");
        var json = Path.Combine(Folder(propsFolder), $"{stem}_water.json");
        if (!File.Exists(image) || !File.Exists(json)) return null;

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(json));
            var root = document.RootElement;
            return new PropWaterData(image, root.GetProperty("floor_px").GetSingle(), root.GetProperty("spill_px").GetSingle());
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    // the water height for a fill from 0 (empty) to 1 (to the brim). Empty is 0, which draws no water at all
    public float LevelFor(double fill) => fill <= 0 ? 0.0f : Floor + ((Spill - Floor) * (float) Math.Min(1.0, fill));
}
