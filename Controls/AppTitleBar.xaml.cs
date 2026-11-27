using System.Windows;
using System.Windows.Controls;
using System.Windows.Shell;

namespace PoE.Controls;

public partial class AppTitleBar : UserControl
{
    public static readonly DependencyProperty ShowMinimizeProperty =
        DependencyProperty.Register(nameof(ShowMinimize), typeof(bool), typeof(AppTitleBar),
            new PropertyMetadata(true));

    public static readonly DependencyProperty ShowMaximizeProperty =
        DependencyProperty.Register(nameof(ShowMaximize), typeof(bool), typeof(AppTitleBar),
            new PropertyMetadata(true));

    private Window? _window;

    public AppTitleBar()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    public bool ShowMinimize
    {
        get => (bool)GetValue(ShowMinimizeProperty);
        set => SetValue(ShowMinimizeProperty, value);
    }

    public bool ShowMaximize
    {
        get => (bool)GetValue(ShowMaximizeProperty);
        set => SetValue(ShowMaximizeProperty, value);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _window = Window.GetWindow(this);
        if (_window == null)
            return;

        TitleText.Text = string.IsNullOrWhiteSpace(_window.Title) ? "PoE" : _window.Title;
        var resize = _window.ResizeMode is ResizeMode.CanResize or ResizeMode.CanResizeWithGrip;
        WindowChrome.SetWindowChrome(_window, new WindowChrome
        {
            CaptionHeight = Height,
            ResizeBorderThickness = resize ? new Thickness(6) : new Thickness(0),
            GlassFrameThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0),
            UseAeroCaptionButtons = false
        });
        _window.StateChanged += OnWindowStateChanged;
        ApplyMaximizedState();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_window != null)
            _window.StateChanged -= OnWindowStateChanged;
        _window = null;
    }

    private void OnWindowStateChanged(object? sender, EventArgs e) => ApplyMaximizedState();

    private void ApplyMaximizedState()
    {
        if (_window == null)
            return;
        var maximized = _window.WindowState == WindowState.Maximized;
        _window.BorderThickness = maximized ? new Thickness(8) : new Thickness(0);
        MaxButton.Content = maximized ? "\uE923" : "\uE922";
        MaxButton.ToolTip = maximized ? "Restore" : "Maximize";
    }

    private void Minimize_OnClick(object sender, RoutedEventArgs e)
    {
        if (_window != null)
            SystemCommands.MinimizeWindow(_window);
    }

    private void Maximize_OnClick(object sender, RoutedEventArgs e)
    {
        if (_window == null)
            return;
        if (_window.WindowState == WindowState.Maximized)
            SystemCommands.RestoreWindow(_window);
        else
            SystemCommands.MaximizeWindow(_window);
    }

    private void Close_OnClick(object sender, RoutedEventArgs e)
    {
        if (_window != null)
            SystemCommands.CloseWindow(_window);
    }
}
