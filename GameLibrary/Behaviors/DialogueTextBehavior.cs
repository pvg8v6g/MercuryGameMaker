using GameLibrary.Dialogue;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace GameLibrary.Behaviors;

/// <summary>
/// Draws a DialogueTextModel in a RichTextBlock: bold, italic, highlight, colours, big and small text and icons, with
/// the letters not yet typed laid out but invisible, so the text never moves as it types. Sizes are relative to the
/// RichTextBlock's own FontSize, so the window and an option can share it.
/// </summary>
public static class DialogueTextBehavior
{
    #region Fields

    private static readonly Brush Hidden = new SolidColorBrush(Colors.Transparent);

    #endregion

    #region Text

    public static readonly DependencyProperty TextProperty = DependencyProperty.RegisterAttached(
        "Text", typeof(DialogueTextModel), typeof(DialogueTextBehavior), new PropertyMetadata(null, OnTextChanged));

    public static DialogueTextModel? GetText(DependencyObject obj) => (DialogueTextModel?) obj.GetValue(TextProperty);

    public static void SetText(DependencyObject obj, DialogueTextModel? value) => obj.SetValue(TextProperty, value);

    // the handler that redraws a block when its model changes, kept so it can be taken off again
    private static readonly DependencyProperty HandlerProperty = DependencyProperty.RegisterAttached(
        "Handler", typeof(EventHandler), typeof(DialogueTextBehavior), new PropertyMetadata(null));

    private static void OnTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not RichTextBlock block) return;

        if (e.OldValue is DialogueTextModel old && block.GetValue(HandlerProperty) is EventHandler handler) old.Changed -= handler;

        if (e.NewValue is DialogueTextModel model)
        {
            EventHandler redraw = (_, _) => Draw(block, model);
            block.SetValue(HandlerProperty, redraw);
            model.Changed += redraw;
        }
        else
        {
            block.SetValue(HandlerProperty, null);
        }

        Draw(block, e.NewValue as DialogueTextModel);
    }

    #endregion

    #region Private Methods

    private static void Draw(RichTextBlock block, DialogueTextModel? model)
    {
        block.Blocks.Clear();
        if (model is null) return;

        Paragraph paragraph = new();
        var remaining = Math.Min(model.Revealed, model.Length);
        foreach (var piece in model.Pieces)
        {
            if (piece.Icon is { } icon)
            {
                paragraph.Inlines.Add(Icon(block, model, icon, piece.Style, remaining > 0));
                remaining--;
                continue;
            }

            var lines = piece.Text.Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                if (i > 0)
                {
                    paragraph.Inlines.Add(new LineBreak());
                    remaining--;
                }

                var line = lines[i];
                var shown = Math.Clamp(remaining, 0, line.Length);
                if (shown > 0) paragraph.Inlines.Add(Run(block, model, line[..shown], piece.Style, true));
                if (shown < line.Length) paragraph.Inlines.Add(Run(block, model, line[shown..], piece.Style, false));
                remaining -= line.Length;
            }
        }

        block.Blocks.Add(paragraph);
    }

    private static Run Run(RichTextBlock block, DialogueTextModel model, string text, DialogueTextStyle style, bool shown)
    {
        Run run = new() { Text = text };
        if (style.Bold) run.FontWeight = FontWeights.Bold;
        if (style.Italic) run.FontStyle = Windows.UI.Text.FontStyle.Italic;
        if (style.Size != DialogueTextSize.Normal) run.FontSize = block.FontSize * DialogueLayout.Scale(style.Size);

        if (!shown) run.Foreground = Hidden;
        else if (style.Color is { } name && model.Palette.Find(name) is { } color) run.Foreground = new SolidColorBrush(color);
        else if (style.Highlight) run.Foreground = new SolidColorBrush(model.Palette.Highlight);
        else run.Foreground = new SolidColorBrush(model.Palette.Text);

        return run;
    }

    // an icon is as tall as the text around it, cut out of its sheet
    private static InlineUIContainer Icon(RichTextBlock block, DialogueTextModel model, Models.GameIcon icon, DialogueTextStyle style, bool shown)
    {
        var size = Math.Round(block.FontSize * DialogueLayout.Scale(style.Size));
        Canvas canvas = new()
        {
            Width = size,
            Height = size,
            Opacity = shown ? 1 : 0,
            Clip = new RectangleGeometry { Rect = new Rect(0, 0, size, size) }
        };

        if (model.Icons.TryGetValue(icon, out var image) && image.Cell.Width > 0)
        {
            var scale = size / image.Cell.Width;
            Image picture = new()
            {
                Source = image.Source,
                Width = image.SheetWidth * scale,
                Height = image.SheetHeight * scale,
                Stretch = Stretch.Fill
            };
            Canvas.SetLeft(picture, -image.Cell.X * scale);
            Canvas.SetTop(picture, -image.Cell.Y * scale);
            canvas.Children.Add(picture);
        }

        return new InlineUIContainer { Child = canvas };
    }

    #endregion
}
