using System.Collections.ObjectModel;
using GameLibrary.Commands;
using GameLibrary.Models.GameData;
using GameLibrary.Services.GameData;
using GameLibrary.Utilities;
using GameMaker.UX.Models.DialogueSettingsPage;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace GameMaker.UX.ViewModels.DialogueSettingsPage;

/// <summary>
/// How dialogue looks and reads (Settings\GameSettings.data): how fast text types out, the highlight colour for ==words==
/// and the speaker's name, and the named colours a line can use with {color:name}.
/// </summary>
public class DialogueSettingsPageViewModel(IGameDataService gameDataService) : BaseViewModel
{
    #region Constants

    // a full dialogue box holds about this many letters, for saying how long one takes to type
    private const int LettersInABox = 200;

    #endregion

    #region Properties

    // the settings are replaced when a game loads, so the page reads them fresh each time it opens
    public GameSettings Settings => gameDataService.GameSettings;

    // letters a second, 0 shows each box at once
    public int TextSpeed
    {
        get => Settings.TextSpeed;
        set
        {
            if (value == Settings.TextSpeed) return;

            Settings.TextSpeed = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsInstantText));
            OnPropertyChanged(nameof(IsTypedText));
            RefreshStory();
        }
    }

    public bool IsInstantText
    {
        get => Settings.TextSpeed <= 0;
        set
        {
            if (value == IsInstantText) return;
            TextSpeed = value ? 0 : 45;
        }
    }

    public bool IsTypedText => !IsInstantText;

    // the colour of ==highlighted== words and of the speaker's name
    public Color HighlightColor
    {
        get => Settings.HighlightColor.ToColorOr(GameLibrary.Dialogue.DialoguePalette.DefaultHighlight);
        set
        {
            if (Settings.HighlightColor == value.ToHex()) return;

            Settings.HighlightColor = value.ToHex();
            OnPropertyChanged();
            OnPropertyChanged(nameof(HighlightBrush));
            OnPropertyChanged(nameof(HighlightHex));
        }
    }

    public SolidColorBrush HighlightBrush => new(HighlightColor);

    public string HighlightHex => HighlightColor.ToHex();

    // the colours {color:name} can use
    public ObservableCollection<TextColorRow> TextColors { get; } = [];

    // how long a box takes to type, in words
    public string TextStory
    {
        get;
        private set => SetField(ref field, value);
    } = string.Empty;

    #endregion

    #region Commands

    public RelayCommand AddTextColorCommand => field ??= new RelayCommand(AddTextColor);

    #endregion

    #region Actions

    protected override Task LoadedAction()
    {
        OnPropertyChanged(nameof(Settings));
        OnPropertyChanged(nameof(TextSpeed));
        OnPropertyChanged(nameof(IsInstantText));
        OnPropertyChanged(nameof(IsTypedText));
        OnPropertyChanged(nameof(HighlightColor));
        OnPropertyChanged(nameof(HighlightBrush));
        OnPropertyChanged(nameof(HighlightHex));
        RefreshTextColors();
        RefreshStory();
        return Task.CompletedTask;
    }

    // a new colour with a name that isn't taken yet
    private void AddTextColor()
    {
        var number = 1;
        while (TextColors.Any(x => string.Equals(x.Name.Trim(), $"color{number}", StringComparison.OrdinalIgnoreCase))) number++;

        TextColors.Add(new TextColorRow($"color{number}", "#FFFFFF", SaveTextColors, RemoveTextColor));
        SaveTextColors();
    }

    private void RemoveTextColor(TextColorRow row)
    {
        TextColors.Remove(row);
        SaveTextColors();
    }

    // the settings are rebuilt from the rows; a row with no name is skipped, and of two with one name the first wins
    private void SaveTextColors()
    {
        Dictionary<string, string> colors = new(StringComparer.OrdinalIgnoreCase);
        foreach (var row in TextColors)
        {
            var name = row.Name.Trim();
            if (name.Length > 0) colors.TryAdd(name, row.Hex);
        }

        Settings.TextColors = colors;
    }

    #endregion

    #region Private Methods

    private void RefreshTextColors()
    {
        TextColors.Clear();
        foreach (var (name, hex) in Settings.TextColors) TextColors.Add(new TextColorRow(name, hex, SaveTextColors, RemoveTextColor));
    }

    private void RefreshStory() =>
        TextStory = Settings.TextSpeed <= 0
            ? "Each dialogue box shows all at once. Holding Shift moves through the boxes quickly."
            : $"Text types out at {Settings.TextSpeed} letters a second, so a full box takes about {LettersInABox / (double) Settings.TextSpeed:0.#} seconds. " +
              "Enter shows the rest of a box at once, and holding Shift races through. {slow} and {fast} in a line change the speed for a few words.";

    #endregion
}
