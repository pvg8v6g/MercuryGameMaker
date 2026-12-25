using GameLibrary.Models;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Text;
using Windows.UI.Text;

namespace GameLibrary.Dialogue;

/// <summary>A piece of shown text in one style, or an icon (Icon set, no text), which counts as one letter.</summary>
public sealed record DialoguePiece(string Text, DialogueTextStyle Style, GameIcon? Icon = null)
{
    public int Length => Icon is null ? Text.Length : 1;
}

/// <summary>A {pause}, a {wait} or a {face:...} (Face is the face as written) before the letter at At is typed.</summary>
public sealed record DialogueMark(int At, DialogueRunKind Kind, double Seconds, string? Face = null);

/// <summary>What one box shows at a time: as many lines as fit in the window. A long paragraph makes several.</summary>
public sealed class DialoguePage
{
    public List<DialoguePiece> Pieces { get; } = [];

    public List<DialogueMark> Marks { get; } = [];

    public int Length => Pieces.Sum(x => x.Length);
}

/// <summary>
/// Turns a box's runs into what's shown: every value tag printed (DialogueValues), then the text split into pages that
/// fit the window. The text is measured with DirectWrite in the same font and sizes the window draws with, so a page
/// never runs past its lines, and the whole page is laid out before it types so words never jump to the next line.
/// </summary>
public static class DialogueLayout
{
    #region Constants

    // the window's text, matching the mockup (26 px at 1.45 line height, two lines a box)
    public const string FontFamily = "Segoe UI";

    public const double FontSize = 26;

    public const double LineHeight = 37.7;

    public const int LinesPerPage = 2;

    // {big} and {small}, relative to the text around them
    public const double BigScale = 1.3;

    public const double SmallScale = 0.8;

    // measured a little narrower than the window draws, so the window always has room for what was measured
    private const double Slack = 8;

    // an icon takes about the width of an em space
    private const string IconStandIn = " ";

    #endregion

    #region Methods

    /// <summary>The runs with every value printed, and the pauses and waits between the letters.</summary>
    public static (List<DialoguePiece> Pieces, List<DialogueMark> Marks) Resolve(IEnumerable<DialogueRun> runs, IDialogueValues values)
    {
        List<DialoguePiece> pieces = [];
        List<DialogueMark> marks = [];
        var length = 0;

        foreach (var run in runs)
        {
            switch (run.Kind)
            {
                case DialogueRunKind.Text:
                    Add(new DialoguePiece(run.Text, run.Style));
                    break;
                case DialogueRunKind.LineBreak:
                    Add(new DialoguePiece("\n", run.Style));
                    break;
                case DialogueRunKind.Value when run.Tag is { } tag:
                    foreach (var (text, icon) in DialogueValues.PrintParts(tag, values))
                    {
                        if (icon is not null) Add(new DialoguePiece(string.Empty, run.Style, icon));
                        Add(new DialoguePiece(text, run.Style));
                    }

                    break;
                case DialogueRunKind.Pause or DialogueRunKind.Wait:
                    marks.Add(new DialogueMark(length, run.Kind, run.Seconds));
                    break;
                case DialogueRunKind.Face:
                    marks.Add(new DialogueMark(length, run.Kind, 0, run.Text));
                    break;
            }
        }

        return (pieces, marks);

        void Add(DialoguePiece piece)
        {
            if (piece.Length == 0) return;
            pieces.Add(piece);
            length += piece.Length;
        }
    }

    /// <summary>The text split into pages of so many lines at this width (in the same pixels the window draws in).</summary>
    public static List<DialoguePage> Paginate(
        IReadOnlyList<DialoguePiece> pieces,
        IReadOnlyList<DialogueMark> marks,
        double width,
        int lines = LinesPerPage,
        double fontSize = FontSize)
    {
        var text = string.Concat(pieces.Select(x => x.Icon is null ? x.Text : IconStandIn));
        var starts = PageStarts(pieces, text, Math.Max(40, width - Slack), Math.Max(1, lines), fontSize);

        List<DialoguePage> pages = [];
        for (var p = 0; p < starts.Count; p++)
        {
            var start = starts[p];
            var end = p + 1 < starts.Count ? starts[p + 1] : text.Length;
            DialoguePage page = new();

            var offset = 0;
            foreach (var piece in pieces)
            {
                var pieceStart = offset;
                offset += piece.Length;
                if (offset <= start || pieceStart >= end) continue;

                if (piece.Icon is not null)
                {
                    page.Pieces.Add(piece);
                    continue;
                }

                var from = Math.Max(start, pieceStart) - pieceStart;
                var to = Math.Min(end, offset) - pieceStart;
                page.Pieces.Add(piece with { Text = piece.Text[from..to] });
            }

            // a line break that ends the page would only add an empty line
            if (page.Pieces.Count > 0 && page.Pieces[^1] is { Icon: null } last && last.Text.EndsWith('\n'))
            {
                page.Pieces[^1] = last with { Text = last.Text.TrimEnd('\n') };
                if (page.Pieces[^1].Length == 0) page.Pieces.RemoveAt(page.Pieces.Count - 1);
            }

            // a mark belongs to the page its letter is on, one after the last letter to the last page
            var isLast = p == starts.Count - 1;
            foreach (var mark in marks.Where(x => x.At >= start && (x.At < end || (isLast && x.At >= end))))
            {
                page.Marks.Add(mark with { At = Math.Min(mark.At, end) - start });
            }

            pages.Add(page);
        }

        return pages;
    }

    // {big} and {small} as a size against the text around them
    public static double Scale(DialogueTextSize size) => size switch
    {
        DialogueTextSize.Big => BigScale,
        DialogueTextSize.Small => SmallScale,
        _ => 1
    };

    #endregion

    #region Private Methods

    /// <summary>
    /// How wide the text is when it wraps at this width, and how many lines it takes: a speech bubble is sized to its
    /// text. Measured a little wide, so the bubble always has room for what was measured.
    /// </summary>
    public static (double Width, int Lines) Measure(IReadOnlyList<DialoguePiece> pieces, double width, double fontSize)
    {
        var text = string.Concat(pieces.Select(x => x.Icon is null ? x.Text : IconStandIn));
        if (text.Length == 0) return (0, 1);

        using var layout = CreateLayout(pieces, text, Math.Max(40, width - Slack), fontSize);
        return (Math.Ceiling(layout.LayoutBounds.Width) + Slack, Math.Max(1, layout.LineMetrics.Length));
    }

    // the text laid out the way the window draws it: the font, its size and each piece's bold, italic and size
    private static CanvasTextLayout CreateLayout(IReadOnlyList<DialoguePiece> pieces, string text, double width, double fontSize)
    {
        using CanvasTextFormat format = new()
        {
            FontFamily = FontFamily,
            FontSize = (float) fontSize,
            WordWrapping = CanvasWordWrapping.Wrap
        };
        CanvasTextLayout layout = new(CanvasDevice.GetSharedDevice(), text, format, (float) width, 100000f);

        var at = 0;
        foreach (var piece in pieces)
        {
            var length = piece.Length;
            if (piece.Style.Bold) layout.SetFontWeight(at, length, new FontWeight { Weight = 700 });
            if (piece.Style.Italic) layout.SetFontStyle(at, length, FontStyle.Italic);
            if (piece.Style.Size != DialogueTextSize.Normal) layout.SetFontSize(at, length, (float) (fontSize * Scale(piece.Style.Size)));
            at += length;
        }

        return layout;
    }

    // where each page starts in the text: every so many lines of the measured layout
    private static List<int> PageStarts(IReadOnlyList<DialoguePiece> pieces, string text, double width, int lines, double fontSize)
    {
        List<int> starts = [0];
        if (text.Length == 0) return starts;

        using var layout = CreateLayout(pieces, text, width, fontSize);

        var position = 0;
        var count = 0;
        foreach (var line in layout.LineMetrics)
        {
            if (count == lines)
            {
                if (position < text.Length) starts.Add(position);
                count = 0;
            }

            position += line.CharacterCount;
            count++;
        }

        return starts;
    }

    #endregion
}
