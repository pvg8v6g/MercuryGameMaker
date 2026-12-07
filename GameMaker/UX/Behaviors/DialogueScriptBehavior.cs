using System.Runtime.CompilerServices;
using GameMaker.UX.ViewModels.Popups.DialogueEditor;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.System;
using Windows.UI;
using Windows.UI.Core;

namespace GameMaker.UX.Behaviors;

/// <summary>
/// Makes a RichEditBox the Dialogue editor's markdown box: plain text in, coloured by DialogueHighlighter, with its
/// own undo (colouring would fill the box's own undo with format changes), the autocomplete keys, and the caret
/// reported to the host. The suggestion list is a Popup the behavior keeps at the caret.
/// </summary>
public static class DialogueScriptBehavior
{
    #region Constants

    // typing within this long of the last change undoes together
    private static readonly TimeSpan UndoMerge = TimeSpan.FromMilliseconds(900);

    private const int UndoLimit = 300;

    #endregion

    #region Attached Properties

    public static readonly DependencyProperty HostProperty = DependencyProperty.RegisterAttached(
        "Host", typeof(IDialogueScriptHost), typeof(DialogueScriptBehavior), new PropertyMetadata(null, OnHostChanged));

    public static IDialogueScriptHost? GetHost(DependencyObject obj) => (IDialogueScriptHost?) obj.GetValue(HostProperty);

    public static void SetHost(DependencyObject obj, IDialogueScriptHost? value) => obj.SetValue(HostProperty, value);

    public static readonly DependencyProperty SuggestionPopupProperty = DependencyProperty.RegisterAttached(
        "SuggestionPopup", typeof(Popup), typeof(DialogueScriptBehavior), new PropertyMetadata(null));

    public static Popup? GetSuggestionPopup(DependencyObject obj) => (Popup?) obj.GetValue(SuggestionPopupProperty);

    public static void SetSuggestionPopup(DependencyObject obj, Popup? value) => obj.SetValue(SuggestionPopupProperty, value);

    #endregion

    #region Fields

    private static readonly ConditionalWeakTable<RichEditBox, State> States = new();

    #endregion

    #region Attach

    private static void OnHostChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not RichEditBox box) return;

        if (States.TryGetValue(box, out var old))
        {
            old.Detach();
            States.Remove(box);
        }

        if (e.NewValue is not IDialogueScriptHost host) return;

        State state = new(box, host);
        States.Add(box, state);
        state.Attach();
    }

    #endregion

    #region State

    private sealed class State(RichEditBox box, IDialogueScriptHost host)
    {
        private string _text = string.Empty;
        private bool _quiet;
        private DateTime _lastEdit = DateTime.MinValue;
        private readonly List<Snapshot> _undo = [];
        private readonly List<Snapshot> _redo = [];

        private RichEditTextDocument Document => box.TextDocument;

        public void Attach()
        {
            box.DisabledFormattingAccelerators = DisabledFormattingAccelerators.All;
            box.ClipboardCopyFormat = RichEditClipboardFormat.PlainText;
            box.IsSpellCheckEnabled = false;
            box.IsTextPredictionEnabled = false;
            Document.UndoLimit = 0;

            SetText(host.Script, 0, 0);

            box.TextChanged += OnTextChanged;
            box.SelectionChanged += OnSelectionChanged;
            box.PreviewKeyDown += OnPreviewKeyDown;
            host.LineRequested += OnLineRequested;
            host.SuggestionPicked += OnSuggestionPicked;
            host.EditRequested += OnEditRequested;
        }

        public void Detach()
        {
            box.TextChanged -= OnTextChanged;
            box.SelectionChanged -= OnSelectionChanged;
            box.PreviewKeyDown -= OnPreviewKeyDown;
            host.LineRequested -= OnLineRequested;
            host.SuggestionPicked -= OnSuggestionPicked;
            host.EditRequested -= OnEditRequested;
        }

        #region Text

        // the box keeps "\r" between paragraphs and one more at the end; the host gets "\n" with the same positions
        private string ReadText()
        {
            Document.GetText(TextGetOptions.None, out var raw);
            if (raw.EndsWith('\r')) raw = raw[..^1];
            return raw.Replace('\r', '\n');
        }

        private void SetText(string text, int start, int end)
        {
            _quiet = true;
            try
            {
                _text = text.ReplaceLineEndings("\n");
                Document.SetText(TextSetOptions.None, _text.Replace('\n', '\r'));
                Colour();
                Document.Selection.SetRange(Math.Min(start, _text.Length), Math.Min(end, _text.Length));
            }
            finally
            {
                _quiet = false;
            }
        }

        private void OnTextChanged(object sender, RoutedEventArgs e)
        {
            if (_quiet) return;

            var text = ReadText();

            // a format change, not an edit
            if (text == _text) return;

            // runs of typing undo together; anything else (a paste, a cut, a suggestion) undoes on its own
            var now = DateTime.UtcNow;
            var typing = Math.Abs(text.Length - _text.Length) == 1 && now - _lastEdit < UndoMerge;
            if (!typing)
            {
                _undo.Add(new Snapshot(_text, Caret));
                if (_undo.Count > UndoLimit) _undo.RemoveAt(0);
            }

            _redo.Clear();
            _lastEdit = now;
            _text = text;

            _quiet = true;
            try
            {
                Colour();
            }
            finally
            {
                _quiet = false;
            }

            host.Edited(text, Caret, true);
            PlacePopup();
        }

        private int Caret => Math.Clamp(Document.Selection.StartPosition, 0, _text.Length);

        private void OnSelectionChanged(object sender, RoutedEventArgs e)
        {
            if (_quiet) return;
            host.CaretMoved(Caret);
        }

        #endregion

        #region Colours

        private void Colour()
        {
            var dark = box.ActualTheme == ElementTheme.Dark;
            var plain = (Application.Current.Resources["TextFillColorPrimaryBrush"] as SolidColorBrush)?.Color ?? (dark ? Colors.White : Colors.Black);

            Document.BatchDisplayUpdates();
            try
            {
                var all = Document.GetRange(0, _text.Length + 1);
                all.CharacterFormat.ForegroundColor = plain;
                all.CharacterFormat.Bold = FormatEffect.Off;
                all.CharacterFormat.Italic = FormatEffect.Off;

                foreach (var span in DialogueHighlighter.Spans(_text))
                {
                    if (span.Length <= 0 || span.Start >= _text.Length) continue;
                    var range = Document.GetRange(span.Start, Math.Min(_text.Length, span.Start + span.Length));
                    range.CharacterFormat.ForegroundColor = ColourOf(span.Kind, dark);
                    if (span.Kind is DialogueSpanKind.Speaker or DialogueSpanKind.Question) range.CharacterFormat.Bold = FormatEffect.On;
                    if (span.Kind is DialogueSpanKind.Stage or DialogueSpanKind.Note) range.CharacterFormat.Italic = FormatEffect.On;
                }
            }
            finally
            {
                Document.ApplyDisplayUpdates();
            }
        }

        private static Color ColourOf(DialogueSpanKind kind, bool dark) => kind switch
        {
            DialogueSpanKind.Speaker => dark ? Hex(0xE8C26A) : Hex(0x9A6B00),
            DialogueSpanKind.Expression => dark ? Hex(0xC792EA) : Hex(0x7B3FA0),
            DialogueSpanKind.Tag => dark ? Hex(0x7FD1C7) : Hex(0x0F7B70),
            DialogueSpanKind.Question or DialogueSpanKind.Option => dark ? Hex(0xF78C6C) : Hex(0xB54A12),
            DialogueSpanKind.Variable => dark ? Hex(0x9CDC7A) : Hex(0x3B7D12),
            DialogueSpanKind.Note => dark ? Hex(0x6A9955) : Hex(0x4F7F3A),
            _ => dark ? Hex(0x8A8A8A) : Hex(0x808080)
        };

        private static Color Hex(int rgb) => Color.FromArgb(255, (byte) (rgb >> 16), (byte) (rgb >> 8), (byte) rgb);

        #endregion

        #region Keys

        private void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (host.IsSuggesting)
            {
                switch (e.Key)
                {
                    case VirtualKey.Up:
                        host.MoveSuggestion(-1);
                        e.Handled = true;
                        return;
                    case VirtualKey.Down:
                        host.MoveSuggestion(1);
                        e.Handled = true;
                        return;
                    case VirtualKey.PageUp:
                        host.MoveSuggestion(-8);
                        e.Handled = true;
                        return;
                    case VirtualKey.PageDown:
                        host.MoveSuggestion(8);
                        e.Handled = true;
                        return;
                    case VirtualKey.Enter or VirtualKey.Tab:
                        Accept();
                        e.Handled = true;
                        return;
                    case VirtualKey.Escape:
                        host.CloseSuggestions();
                        e.Handled = true;
                        return;
                }
            }

            if (!IsDown(VirtualKey.Control)) return;
            if (e.Key == VirtualKey.Z && !IsDown(VirtualKey.Shift))
            {
                Undo();
                e.Handled = true;
            }
            else if (e.Key == VirtualKey.Y || (e.Key == VirtualKey.Z && IsDown(VirtualKey.Shift)))
            {
                Redo();
                e.Handled = true;
            }
        }

        private static bool IsDown(VirtualKey key) => InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);

        private void Undo()
        {
            if (_undo.Count == 0) return;
            _redo.Add(new Snapshot(_text, Caret));
            var snapshot = _undo[^1];
            _undo.RemoveAt(_undo.Count - 1);
            Restore(snapshot);
        }

        private void Redo()
        {
            if (_redo.Count == 0) return;
            _undo.Add(new Snapshot(_text, Caret));
            var snapshot = _redo[^1];
            _redo.RemoveAt(_redo.Count - 1);
            Restore(snapshot);
        }

        private void Restore(Snapshot snapshot)
        {
            host.CloseSuggestions();
            SetText(snapshot.Text, snapshot.Caret, snapshot.Caret);
            _lastEdit = DateTime.MinValue;
            host.Edited(_text, Caret, false);
        }

        #endregion

        #region Suggestions

        private void Accept()
        {
            if (host.AcceptSuggestion() is not { } edit) return;
            Apply(edit);
        }

        private void Apply(DialogueScriptEdit edit)
        {
            // an accepted suggestion or a guide example is its own undo step
            _lastEdit = DateTime.MinValue;
            var start = Math.Clamp(edit.Start, 0, _text.Length);
            var end = Math.Clamp(edit.Start + edit.Length, start, _text.Length);
            // typed over the selection, so the caret ends after it and the next list (names after "item:") opens there
            Document.Selection.SetRange(start, end);
            Document.Selection.TypeText(edit.Insert.Replace('\n', '\r'));
        }

        private void OnSuggestionPicked(object? sender, EventArgs e)
        {
            Accept();
            box.Focus(FocusState.Programmatic);
        }

        private void OnEditRequested(object? sender, DialogueScriptEdit edit)
        {
            host.CloseSuggestions();
            Apply(edit);
            box.Focus(FocusState.Programmatic);
        }

        // the list sits just under the caret
        private void PlacePopup()
        {
            if (!host.IsSuggesting || GetSuggestionPopup(box) is not { } popup) return;

            Document.Selection.GetRect(PointOptions.ClientCoordinates, out Rect rect, out _);
            popup.HorizontalOffset = rect.Left + box.Padding.Left + box.BorderThickness.Left;
            popup.VerticalOffset = rect.Bottom + box.Padding.Top + box.BorderThickness.Top + 4;
        }

        #endregion

        #region Lines

        private void OnLineRequested(object? sender, int line)
        {
            var start = 0;
            for (var i = 1; i < line && start <= _text.Length; i++)
            {
                var next = _text.IndexOf('\n', start);
                if (next < 0) break;
                start = next + 1;
            }

            start = Math.Min(start, _text.Length);
            var end = _text.IndexOf('\n', start);
            if (end < 0) end = _text.Length;

            box.Focus(FocusState.Programmatic);
            Document.Selection.SetRange(start, end);
            Document.Selection.ScrollIntoView(PointOptions.None);
        }

        #endregion
    }

    private sealed record Snapshot(string Text, int Caret);

    #endregion
}
