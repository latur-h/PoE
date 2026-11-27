using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using PoE.dlls.GameData;

namespace PoE.GameData;

public static class ModContentSuggest
{
    private const int MinSearchLength = 2;
    private const int PageSize = 50;

    public static void Attach(TextBox box, Func<IModSuggestionStrategy> strategy)
    {
        if (box.Tag is State)
            return;

        var popup = new Popup
        {
            PlacementTarget = box,
            Placement = PlacementMode.Bottom,
            StaysOpen = false,
            AllowsTransparency = true,
        };
        var list = new ListBox
        {
            MaxHeight = 280,
            MinWidth = 360,
            Background = (Brush)box.FindResource("PanelBrush"),
            Foreground = (Brush)box.FindResource("TextBrush"),
            BorderBrush = (Brush)box.FindResource("LineBrush"),
        };
        popup.Child = list;

        var state = new State(box, popup, list, strategy);
        box.Tag = state;
        box.TextChanged += (_, _) => state.Schedule();
        box.PreviewKeyDown += (_, e) => state.OnKey(e);
        box.LostFocus += (_, _) =>
        {
            if (!popup.IsKeyboardFocusWithin)
                state.Hide();
        };
        list.MouseLeftButtonUp += (_, _) => state.AcceptSelected();
    }

    private sealed class State
    {
        private readonly TextBox _box;
        private readonly Popup _popup;
        private readonly ListBox _list;
        private readonly Func<IModSuggestionStrategy> _strategy;
        private readonly DispatcherTimer _debounce;
        private int _generation;
        private bool _accepting;
        private List<ModSuggestionItem> _items = [];

        public State(TextBox box, Popup popup, ListBox list, Func<IModSuggestionStrategy> strategy)
        {
            _box = box;
            _popup = popup;
            _list = list;
            _strategy = strategy;
            _debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
            _debounce.Tick += (_, _) =>
            {
                _debounce.Stop();
                _ = SearchAsync();
            };
        }

        public void Schedule()
        {
            if (_accepting || !_box.IsKeyboardFocusWithin)
                return;
            _debounce.Stop();
            _debounce.Start();
        }

        public void OnKey(KeyEventArgs e)
        {
            if (!_popup.IsOpen || _list.Items.Count == 0)
                return;

            if (e.Key == Key.Down)
            {
                _list.SelectedIndex = Math.Min(_list.SelectedIndex + 1, _list.Items.Count - 1);
                e.Handled = true;
            }
            else if (e.Key == Key.Up)
            {
                _list.SelectedIndex = Math.Max(_list.SelectedIndex - 1, 0);
                e.Handled = true;
            }
            else if (e.Key == Key.Enter && _list.SelectedIndex >= 0)
            {
                AcceptSelected();
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                Hide();
                e.Handled = true;
            }
        }

        public void AcceptSelected()
        {
            if (_list.SelectedIndex < 0 || _list.SelectedIndex >= _items.Count)
                return;

            var strategy = _strategy();
            var caret = _box.CaretIndex;
            var text = _box.Text;
            var insert = strategy.FormatInsert(_items[_list.SelectedIndex], ActivePhrase(text, caret));
            var start = SegmentStart(text, caret);
            _accepting = true;
            _box.Text = ReplaceSegment(text, caret, insert);
            _box.CaretIndex = Math.Min(_box.Text.Length, start + insert.Length);
            _accepting = false;
            Hide();
            _box.Focus();
        }

        public void Hide()
        {
            _debounce.Stop();
            _popup.IsOpen = false;
            _items = [];
            _list.ItemsSource = null;
        }

        private async Task SearchAsync()
        {
            var phrase = ActivePhrase(_box.Text, _box.CaretIndex).Trim();
            if (phrase.Length < MinSearchLength || !GameDataSession.Suggestions.IsReady)
            {
                Hide();
                return;
            }

            var strategy = _strategy();
            var generation = ++_generation;
            List<ModSuggestionItem> items;
            try
            {
                items = await Task.Run(() => strategy.Search(GameDataSession.Database, phrase, PageSize, 0).ToList());
            }
            catch
            {
                if (generation == _generation)
                    Hide();
                return;
            }

            if (generation != _generation || !_box.IsKeyboardFocusWithin)
                return;

            if (items.Count == 0)
            {
                Hide();
                return;
            }

            _items = items;
            _list.ItemsSource = items.Select(item => strategy.FormatDisplay(item, phrase)).ToList();
            _list.SelectedIndex = -1;
            _popup.Width = Math.Max(_box.ActualWidth, strategy.SuggestionPopupMinWidth);
            _popup.IsOpen = true;
        }

        private static int SegmentStart(string text, int caret)
        {
            if (!text.Contains('|'))
                return 0;
            var clamped = Math.Clamp(caret, 0, text.Length);
            var start = text.LastIndexOf('|', Math.Max(0, clamped - 1));
            return start < 0 ? 0 : start + 1;
        }

        private static string ActivePhrase(string text, int caret)
        {
            if (string.IsNullOrEmpty(text) || !text.Contains('|'))
                return text;

            var start = SegmentStart(text, caret);
            var end = text.IndexOf('|', Math.Clamp(caret, 0, text.Length));
            if (end < 0)
                end = text.Length;
            return text[start..end];
        }

        private static string ReplaceSegment(string text, int caret, string replacement)
        {
            if (!text.Contains('|'))
                return replacement;

            var clamped = Math.Clamp(caret, 0, text.Length);
            var start = text.LastIndexOf('|', Math.Max(0, clamped - 1));
            start = start < 0 ? 0 : start + 1;
            var end = text.IndexOf('|', clamped);
            if (end < 0)
                end = text.Length;
            return text[..start] + replacement + text[end..];
        }
    }
}
