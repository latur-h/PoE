using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using PoE.dlls.Logger;

namespace PoE.Pages;

public partial class LogsPage : UserControl
{
    private static readonly Brush InfoBrush = Freeze(Color.FromRgb(0xF2, 0xF3, 0xF5));
    private static readonly Brush WarnBrush = Freeze(Color.FromRgb(230, 180, 80));
    private static readonly Brush ErrorBrush = Freeze(Color.FromRgb(230, 100, 100));
    private static readonly Brush DebugBrush = Freeze(Color.FromRgb(124, 127, 151));

    private readonly LogBuffer _buffer = AppLog.Buffer;
    private List<LogRow> _rows = [];

    public LogsPage()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            _buffer.Changed += OnBufferChanged;
            Rebuild();
        };
        Unloaded += (_, _) => _buffer.Changed -= OnBufferChanged;
    }

    private void Filter_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded)
            return;
        Rebuild();
    }

    private void Clear_Click(object sender, RoutedEventArgs e) => _buffer.Clear();

    private void Copy_Click(object sender, RoutedEventArgs e) =>
        CopyLines(_rows.Select(row => row.Entry.FormatLine()));

    private void LogList_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.C || Keyboard.Modifiers != ModifierKeys.Control)
            return;

        var selected = LogList.SelectedItems.Cast<LogRow>().Select(row => row.Entry.FormatLine()).ToList();
        CopyLines(selected.Count > 0 ? selected : _rows.Select(row => row.Entry.FormatLine()));
        e.Handled = true;
    }

    private void OnBufferChanged()
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(Rebuild);
            return;
        }

        Rebuild();
    }

    private void Rebuild()
    {
        var search = SearchBox.Text.Trim();
        var level = LevelBox.SelectedIndex;
        var snapshot = _buffer.Snapshot();
        _rows = snapshot
            .Where(PassesCategory)
            .Where(entry => PassesLevel(entry, level))
            .Where(entry => entry.MatchesSearch(search))
            .Select(entry => new LogRow(entry))
            .ToList();

        LogList.ItemsSource = _rows;
        CountText.Text = $"{_rows.Count} / {_buffer.Count}";
        if (_rows.Count > 0)
            LogList.ScrollIntoView(_rows[^1]);
    }

    private bool PassesCategory(LogEntry entry) => entry.Category switch
    {
        LogCategory.Gambler => GamblerBox.IsChecked == true,
        LogCategory.Flask => FlaskBox.IsChecked == true,
        LogCategory.System => SystemBox.IsChecked == true,
        _ => true,
    };

    private static bool PassesLevel(LogEntry entry, int level) => level switch
    {
        1 => true,
        2 => entry.Severity is LogSeverity.Warn or LogSeverity.Error,
        3 => entry.Severity == LogSeverity.Error,
        _ => entry.Severity != LogSeverity.Debug,
    };

    private static void CopyLines(IEnumerable<string> lines)
    {
        var text = string.Join(Environment.NewLine, lines);
        if (text.Length == 0)
            return;
        Clipboard.SetText(text);
    }

    private static SolidColorBrush Freeze(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private sealed class LogRow
    {
        public LogRow(LogEntry entry)
        {
            Entry = entry;
            Line = entry.FormatLine();
            Brush = entry.Severity switch
            {
                LogSeverity.Warn => WarnBrush,
                LogSeverity.Error => ErrorBrush,
                LogSeverity.Debug => DebugBrush,
                _ => InfoBrush,
            };
        }

        public LogEntry Entry { get; }

        public string Line { get; }

        public Brush Brush { get; }
    }
}
