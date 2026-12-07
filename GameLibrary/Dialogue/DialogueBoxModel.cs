using System.Collections.ObjectModel;
using GameLibrary.Enumerations;
using MercuryLibrary.WinUI3Components;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace GameLibrary.Dialogue;

/// <summary>
/// What the dialogue window shows (DialogueBoxView): the speaker's name and bust, the text, the arrow and the ask
/// panels. The game's DialogueWindow and the editor's preview both fill one, on the ui thread only.
/// </summary>
public partial class DialogueBoxModel : PropertyChangedUpdater
{
    #region Constants

    // the bust stands on the window's top edge, about 340 px in a 1280 x 720 view
    public const double BustSize = 340;

    public const double WindowHeight = 176;

    public const double DimHeight = 140;

    // the window sits this far in from the sides and the bottom (or top) of the screen
    public const double Edge = 40;

    public const double EdgeBottom = 28;

    // the text runs inside the window's padding: 40 on the left, 32 on the right
    public const double TextInset = 72;

    // narration over a dim strip or nothing is kept to a readable width in the middle
    public const double CenteredWidth = 820;

    // the options panel is as wide as it needs to be, up to this
    public const double OptionsWidth = 600;

    // with the speaker on one side and the one answering on the other
    public const double OptionsBetweenBusts = 500;

    #endregion

    #region Window

    public bool IsOpen
    {
        get;
        set => SetField(ref field, value);
    }

    public DialoguePosition Position
    {
        get;
        set
        {
            if (!SetField(ref field, value)) return;
            OnPropertyChanged(nameof(WindowAlignment));
            OnPropertyChanged(nameof(WindowMargin));
            OnPropertyChanged(nameof(BustRow));
            OnPropertyChanged(nameof(WindowRow));
            OnPropertyChanged(nameof(AskRow));
        }
    }

    public DialogueBackground Background
    {
        get;
        set
        {
            if (!SetField(ref field, value)) return;
            OnPropertyChanged(nameof(IsWindowBackground));
            OnPropertyChanged(nameof(IsDimBackground));
            OnPropertyChanged(nameof(WindowMargin));
            OnPropertyChanged(nameof(PanelHeight));
            OnPropertyChanged(nameof(TextWidth));
            OnPropertyChanged(nameof(TextAlignment));
            OnPropertyChanged(nameof(ContentAlignment));
        }
    }

    public VerticalAlignment WindowAlignment => Position switch
    {
        DialoguePosition.Top => VerticalAlignment.Top,
        DialoguePosition.Middle => VerticalAlignment.Center,
        _ => VerticalAlignment.Bottom
    };

    // the dim strip runs the whole width, the window keeps its edges
    public Thickness WindowMargin
    {
        get
        {
            var side = Background == DialogueBackground.Window ? Edge : 0;
            return Position switch
            {
                DialoguePosition.Top => new Thickness(side, EdgeBottom, side, 0),
                DialoguePosition.Middle => new Thickness(side, 0, side, 0),
                _ => new Thickness(side, 0, side, EdgeBottom)
            };
        }
    }

    // at the top of the screen the bust and the panels hang below the window, everywhere else they stand above it
    public int BustRow => Position == DialoguePosition.Top ? 2 : 0;

    public int WindowRow => 1;

    public int AskRow => BustRow;

    public bool IsWindowBackground => Background == DialogueBackground.Window;

    public bool IsDimBackground => Background == DialogueBackground.Dim;

    public double PanelHeight => Background == DialogueBackground.Window ? WindowHeight : DimHeight;

    // the width the text is laid out at for a background and the game's width (the game measures pages with it)
    public static double TextWidthFor(DialogueBackground background, double gameWidth) => background == DialogueBackground.Window
        ? Math.Max(100, gameWidth - (Edge * 2) - TextInset)
        : Math.Min(CenteredWidth, Math.Max(100, gameWidth - (Edge * 2)));

    public double GameWidth
    {
        get;
        set
        {
            if (!SetField(ref field, value)) return;
            OnPropertyChanged(nameof(TextWidth));
        }
    } = 1280;

    public double TextWidth => TextWidthFor(Background, GameWidth);

    public TextAlignment TextAlignment => Background == DialogueBackground.Window ? TextAlignment.Left : TextAlignment.Center;

    public HorizontalAlignment ContentAlignment => Background == DialogueBackground.Window ? HorizontalAlignment.Left : HorizontalAlignment.Center;

    #endregion

    #region Speaker

    public string? Name
    {
        get;
        set
        {
            if (!SetField(ref field, value)) return;
            OnPropertyChanged(nameof(HasName));
        }
    }

    public bool HasName => !string.IsNullOrEmpty(Name);

    public Brush NameBrush
    {
        get;
        set => SetField(ref field, value);
    } = new SolidColorBrush(DialoguePalette.DefaultHighlight);

    public DialogueTextModel? Text
    {
        get;
        set => SetField(ref field, value);
    }

    // the box is waiting for the key
    public bool ShowArrow
    {
        get;
        set => SetField(ref field, value);
    }

    // the bust: the picture (a whole portrait, or a sheet with the cell to show) placed so the cell fills the bust
    public ImageSource? Bust
    {
        get;
        private set
        {
            if (!SetField(ref field, value)) return;
            OnPropertyChanged(nameof(HasBust));
        }
    }

    public bool HasBust => Bust is not null;

    public double BustImageWidth { get; private set; } = BustSize;

    public double BustImageHeight { get; private set; } = BustSize;

    public double BustImageLeft { get; private set; }

    public double BustImageTop { get; private set; }

    public bool BustOnRight
    {
        get;
        set
        {
            if (!SetField(ref field, value)) return;
            OnPropertyChanged(nameof(BustAlignment));
            OnPropertyChanged(nameof(AskAlignment));
        }
    }

    public HorizontalAlignment BustAlignment => BustOnRight ? HorizontalAlignment.Right : HorizontalAlignment.Left;

    // while a question is asked, the one answering (the party leader unless the question names someone) stands on the
    // other side from the speaker
    public ImageSource? ChooserBust
    {
        get;
        private set
        {
            if (!SetField(ref field, value)) return;
            OnPropertyChanged(nameof(HasChooserBust));
            OnPropertyChanged(nameof(AskAlignment));
            OnPropertyChanged(nameof(AskMargin));
            OnPropertyChanged(nameof(OptionsMaxWidth));
        }
    }

    public bool HasChooserBust => ChooserBust is not null;

    public double ChooserImageWidth { get; private set; } = BustSize;

    public double ChooserImageHeight { get; private set; } = BustSize;

    public double ChooserImageLeft { get; private set; }

    public double ChooserImageTop { get; private set; }

    public bool ChooserOnRight
    {
        get;
        set
        {
            if (!SetField(ref field, value)) return;
            OnPropertyChanged(nameof(ChooserAlignment));
            OnPropertyChanged(nameof(AskAlignment));
            OnPropertyChanged(nameof(AskMargin));
        }
    }

    public HorizontalAlignment ChooserAlignment => ChooserOnRight ? HorizontalAlignment.Right : HorizontalAlignment.Left;

    // the ask panels sit beside the one answering, toward the middle, or on the side away from the speaker's bust
    public HorizontalAlignment AskAlignment => HasChooserBust
        ? ChooserAlignment
        : BustOnRight ? HorizontalAlignment.Left : HorizontalAlignment.Right;

    public Thickness AskMargin => !HasChooserBust
        ? new Thickness(0, 16, 0, 16)
        : ChooserOnRight
            ? new Thickness(0, 16, BustSize + 8, 16)
            : new Thickness(BustSize + 8, 16, 0, 16);

    // between two busts the options have less room
    public double OptionsMaxWidth => HasChooserBust ? OptionsBetweenBusts : OptionsWidth;

    #endregion

    #region Choose

    public bool IsChoosing
    {
        get;
        set => SetField(ref field, value);
    }

    // the options in view (a long list scrolls with the cursor)
    public ObservableCollection<DialogueOptionRow> Options { get; } = [];

    public bool MoreAbove
    {
        get;
        set => SetField(ref field, value);
    }

    public bool MoreBelow
    {
        get;
        set => SetField(ref field, value);
    }

    #endregion

    #region Number

    public bool IsNumber
    {
        get;
        set => SetField(ref field, value);
    }

    public ObservableCollection<DialogueDigitRow> Digits { get; } = [];

    #endregion

    #region Text

    public bool IsTextEntry
    {
        get;
        set => SetField(ref field, value);
    }

    public string EnteredText
    {
        get;
        set => SetField(ref field, value);
    } = string.Empty;

    // "6 / 12"
    public string EnteredCount
    {
        get;
        set => SetField(ref field, value);
    } = string.Empty;

    #endregion

    #region Item

    public bool IsItem
    {
        get;
        set => SetField(ref field, value);
    }

    public ObservableCollection<DialogueItemRow> Items { get; } = [];

    // the party carries nothing the question lists
    public bool HasNoItems
    {
        get;
        set => SetField(ref field, value);
    }

    #endregion

    #region Methods

    // a portrait shown whole, or the cell of a face sheet: either way scaled so the cell fills the bust
    public void SetBust(ImageSource? source, Windows.Foundation.Rect cell, double sheetWidth, double sheetHeight)
    {
        if (source is null || cell.Width <= 0 || cell.Height <= 0)
        {
            Bust = null;
            return;
        }

        var scale = BustSize / Math.Max(cell.Width, cell.Height);
        BustImageWidth = sheetWidth * scale;
        BustImageHeight = sheetHeight * scale;
        BustImageLeft = -cell.X * scale;
        BustImageTop = -cell.Y * scale;
        OnPropertyChanged(nameof(BustImageWidth));
        OnPropertyChanged(nameof(BustImageHeight));
        OnPropertyChanged(nameof(BustImageLeft));
        OnPropertyChanged(nameof(BustImageTop));
        Bust = source;
    }

    // the one answering a question, placed the same way as the bust
    public void SetChooser(ImageSource? source, Windows.Foundation.Rect cell, double sheetWidth, double sheetHeight)
    {
        if (source is null || cell.Width <= 0 || cell.Height <= 0)
        {
            ChooserBust = null;
            return;
        }

        var scale = BustSize / Math.Max(cell.Width, cell.Height);
        ChooserImageWidth = sheetWidth * scale;
        ChooserImageHeight = sheetHeight * scale;
        ChooserImageLeft = -cell.X * scale;
        ChooserImageTop = -cell.Y * scale;
        OnPropertyChanged(nameof(ChooserImageWidth));
        OnPropertyChanged(nameof(ChooserImageHeight));
        OnPropertyChanged(nameof(ChooserImageLeft));
        OnPropertyChanged(nameof(ChooserImageTop));
        ChooserBust = source;
    }

    // closes every ask panel, and the one answering goes with them
    public void ClearAsk()
    {
        SetChooser(null, Windows.Foundation.Rect.Empty, 0, 0);
        IsChoosing = false;
        IsNumber = false;
        IsTextEntry = false;
        IsItem = false;
        MoreAbove = false;
        MoreBelow = false;
        HasNoItems = false;
        Options.Clear();
        Digits.Clear();
        Items.Clear();
    }

    #endregion
}

/// <summary>The look of a selected row or cell in the ask panels: the highlight gold edge on a faint gold fill.</summary>
public abstract partial class DialogueSelectable : PropertyChangedUpdater
{
    private static readonly Brush SelectedFill = new SolidColorBrush(Windows.UI.Color.FromArgb(0x24, 0xF2, 0xD5, 0x8A));
    private static readonly Brush SelectedEdge = new SolidColorBrush(DialoguePalette.DefaultHighlight);
    private static readonly Brush None = new SolidColorBrush(Colors.Transparent);

    public bool IsSelected
    {
        get;
        set
        {
            if (!SetField(ref field, value)) return;
            OnPropertyChanged(nameof(Fill));
            OnPropertyChanged(nameof(Edge));
        }
    }

    public Brush Fill => IsSelected ? SelectedFill : None;

    public Brush Edge => IsSelected ? SelectedEdge : None;
}

/// <summary>A Choose option in view. A greyed-out one shows but can't be picked.</summary>
public partial class DialogueOptionRow(DialogueTextModel text, bool isGrey) : DialogueSelectable
{
    public DialogueTextModel Text => text;

    public bool IsGrey => isGrey;
}

/// <summary>One digit of a Number question.</summary>
public partial class DialogueDigitRow : DialogueSelectable
{
    public int Value
    {
        get;
        set
        {
            if (!SetField(ref field, value)) return;
            OnPropertyChanged(nameof(Digit));
        }
    }

    public string Digit => Value.ToString();
}

/// <summary>Something the party carries, in an Item question: its icon, name and how many.</summary>
public partial class DialogueItemRow(string name, int count) : DialogueSelectable
{
    public string Name => name;

    public string Count => $"×{count}";

    public ImageSource? Icon { get; private set; }

    public double IconWidth { get; private set; } = 28;

    public double IconHeight { get; private set; } = 28;

    public double IconLeft { get; private set; }

    public double IconTop { get; private set; }

    public void SetIcon(DialogueIconImage? image)
    {
        if (image is null || image.Cell.Width <= 0) return;
        var scale = 28 / image.Cell.Width;
        IconWidth = image.SheetWidth * scale;
        IconHeight = image.SheetHeight * scale;
        IconLeft = -image.Cell.X * scale;
        IconTop = -image.Cell.Y * scale;
        Icon = image.Source;
        OnPropertyChanged(nameof(IconWidth));
        OnPropertyChanged(nameof(IconHeight));
        OnPropertyChanged(nameof(IconLeft));
        OnPropertyChanged(nameof(IconTop));
        OnPropertyChanged(nameof(Icon));
    }
}
