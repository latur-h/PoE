using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using PoE.Automation;
using PoE.Config;
using PoE.Pages;

namespace PoE;

public partial class MainWindow : Window, INotifyPropertyChanged
{
    private readonly Dictionary<string, UserControl> _pages = new(StringComparer.OrdinalIgnoreCase);
    private readonly UserConfig _config = UserConfigFile.Load();
    private string _currentPage = "Flasks";

    public MainWindow()
    {
        InitializeComponent();
        DataContext = this;
        if (_config.WindowWidth >= 640)
            Width = _config.WindowWidth;
        if (_config.WindowHeight >= 480)
            Height = _config.WindowHeight;
        App.Automation.Start(_config.InputProcessName, _config.Modifiers?.GetCoorinatesKey);
        Closed += (_, _) => App.Automation.Dispose();
        ShowPage("Flasks");
    }

    public string CurrentPage
    {
        get => _currentPage;
        private set
        {
            if (string.Equals(_currentPage, value, StringComparison.OrdinalIgnoreCase))
                return;
            _currentPage = value;
            OnPropertyChanged();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void Nav_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string page })
            ShowPage(page);
    }

    private void ShowPage(string page)
    {
        if (!_pages.TryGetValue(page, out var view))
        {
            view = CreatePage(page);
            _pages[page] = view;
        }

        CurrentPage = page;
        var fill = page is "Notes";
        PageScroll.Visibility = fill ? Visibility.Collapsed : Visibility.Visible;
        FillHost.Visibility = fill ? Visibility.Visible : Visibility.Collapsed;
        if (fill)
            FillHost.Content = view;
        else
            PageHost.Content = view;
    }

    private UserControl CreatePage(string page) => page switch
    {
        "Notes" => new NotesPage(_config),
        "Gamble" => new GamblePage(_config),
        "Orbs" => new OrbsPage(_config),
        "Macros" => new MacrosPage(_config),
        "Settings" => new SettingsPage(_config),
        "Logs" => new LogsPage(),
        "Flasks" => new FlasksPage(_config),
        _ => new FlasksPage(_config),
    };

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
