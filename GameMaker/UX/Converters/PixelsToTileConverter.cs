using GameLibrary.Services.GameData;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Data;

namespace GameMaker.UX.Converters;

/// <summary>
/// A pixel box's header with the tile it falls on: 336 on a 48 grid is "Target X (px): tile 7", 350 is
/// "Target X (px): tile 7 + 14". The parameter is the header's own text.
/// </summary>
public class PixelsToTileConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        var header = parameter as string ?? string.Empty;
        if (value is not int pixels) return header;

        var grid = AppMain.App.Services?.GetService<IGameDataService>()?.GridSize ?? 48;
        if (grid <= 0) return header;

        var tile = (int) Math.Floor(pixels / (double) grid);
        var rest = pixels - (tile * grid);
        return rest == 0 ? $"{header}: tile {tile}" : $"{header}: tile {tile} + {rest}";
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
    {
        throw new NotImplementedException();
    }
}
