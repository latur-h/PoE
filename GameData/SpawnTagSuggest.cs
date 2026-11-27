using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using PoE.dlls.GameData;

namespace PoE.GameData;

public static class SpawnTagSuggest
{
    private const int PageSize = 50;

    public static void Attach(TextBox box, Func<bool> eldritchScope)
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
            MinWidth = 220,
            Background = (Brush)box.FindResource("PanelBrush"),
            Foreground = (Brush)box.FindResource("TextBrush"),
            BorderBrush = (Brush)box.FindResource("LineBrush"),
        };
        popup.Child = list;

        var state = new State(box, popup, list, eldritchScope);
        box.Tag = state;
        box.TextChanged += (_, _) => state.Schedule();
        box.PreviewKeyDown += (_, e) => state.OnKey(e);
        box.LostFocus += (_, _) =>
        {
            if (!popup.IsKeyboardFocusWithin)
                state.Hide();
            state.PaintValidity();
        };
        list.MouseLeftButtonUp += (_, _) => state.AcceptSelected();
    }

    private sealed class State
    {
        private readonly TextBox _box;
        private readonly Popup _popup;
        private readonly ListBox _list;
        private readonly Func<bool> _eldritchScope;
        private readonly DispatcherTimer _debounce;
        private int _generation;
        private bool _accepting;
        private List<string> _tags = [];

        public State(TextBox box, Popup popup, ListBox list, Func<bool> eldritchScope)
        {
            _box = box;
            _popup = popup;
            _list = list;
            _eldritchScope = eldritchScope;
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
            if (_list.SelectedIndex < 0 || _list.SelectedIndex >= _tags.Count)
                return;

            _accepting = true;
            _box.Text = ModSpawnTagDisplay.GetDisplayName(_tags[_list.SelectedIndex]);
            _box.CaretIndex = _box.Text.Length;
            _accepting = false;
            Hide();
            _box.Focus();
            PaintValidity();
        }

        public void Hide()
        {
            _debounce.Stop();
            _popup.IsOpen = false;
            _tags = [];
            _list.ItemsSource = null;
        }

        public void PaintValidity()
        {
            var text = _box.Text.Trim();
            if (text.Length == 0 || !GameDataSession.Suggestions.IsReady)
            {
                _box.ClearValue(Control.ForegroundProperty);
                return;
            }

            var known = GameDataSession.Suggestions.SpawnTagExists(text, _eldritchScope());
            _box.Foreground = (Brush)_box.FindResource(known ? "TextBrush" : "OffBrush");
        }

        private async Task SearchAsync()
        {
            var term = _box.Text.Trim();
            if (term.Length == 0 || !GameDataSession.Suggestions.IsReady)
            {
                Hide();
                PaintValidity();
                return;
            }

            var armourOnly = _eldritchScope();
            var generation = ++_generation;
            List<string> tags;
            try
            {
                tags = await Task.Run(() =>
                    GameDataSession.Suggestions.SearchSpawnTags(term, PageSize, armourOnly).ToList());
            }
            catch
            {
                if (generation == _generation)
                    Hide();
                return;
            }

            if (generation != _generation || !_box.IsKeyboardFocusWithin)
                return;

            PaintValidity();
            if (tags.Count == 0)
            {
                Hide();
                return;
            }

            _tags = tags;
            _list.ItemsSource = tags.Select(ModSpawnTagDisplay.GetDisplayName).ToList();
            _list.SelectedIndex = -1;
            _popup.Width = Math.Max(_box.ActualWidth, 220);
            _popup.IsOpen = true;
        }
    }
}
