using System.Globalization;
using GameLibrary.Models.GameData;
using Windows.UI;

namespace GameLibrary.Dialogue;

/// <summary>
/// The colours dialogue text uses: plain text, ==highlight== (also the speaker's name), greyed-out options and the
/// game's named colours for {color:name}. A colour can also be written as a hex value ({color:#E0605A}).
/// </summary>
public sealed record DialoguePalette(Color Text, Color Highlight, Color Grey, IReadOnlyDictionary<string, Color> Colors)
{
    #region Constants

    // the shared interface look (Interface.xaml): InterfaceTextBrush and the subtle grey
    public static readonly Color DefaultText = Color.FromArgb(255, 0xF3, 0xEE, 0xE2);

    public static readonly Color DefaultGrey = Color.FromArgb(255, 0x8C, 0x86, 0x79);

    public static readonly Color DefaultHighlight = Color.FromArgb(255, 0xF2, 0xD5, 0x8A);

    #endregion

    #region Methods

    public static DialoguePalette From(GameSettings settings)
    {
        Dictionary<string, Color> colors = new(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, hex) in settings.TextColors)
        {
            if (Parse(hex) is { } color) colors[name] = color;
        }

        return new DialoguePalette(DefaultText, Parse(settings.HighlightColor) ?? DefaultHighlight, DefaultGrey, colors);
    }

    // a named colour or a hex value, null when it's neither
    public Color? Find(string name) => Colors.TryGetValue(name, out var color) ? color : Parse(name);

    // the same palette for text that can't be picked (a greyed-out option)
    public DialoguePalette Greyed() => this with { Text = Grey };

    // #RGB, #RRGGBB or #AARRGGBB
    public static Color? Parse(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return null;
        var value = hex.Trim().TrimStart('#');
        if (value.Length == 3) value = string.Concat(value.Select(x => $"{x}{x}"));
        if (value.Length == 6) value = "FF" + value;
        if (value.Length != 8 || !uint.TryParse(value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var argb)) return null;

        return Color.FromArgb((byte) (argb >> 24), (byte) (argb >> 16), (byte) (argb >> 8), (byte) argb);
    }

    #endregion
}
