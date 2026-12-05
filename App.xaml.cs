using System.Windows;
using PoE.Automation;
using PoE.Flasks;
using PoE.Gamble;
using PoE.Macros;

namespace PoE;

public partial class App : Application
{
    private const string MutexName = "Global\\poe_app";

    private static Mutex? _mutex;
    private static bool _ownsMutex;
    private static bool _released;

    public static AppAutomation Automation { get; } = new();

    public static MacroRuntime Macros { get; } = new();

    public static FlaskRuntime Flasks { get; } = new();

    public static GambleRuntime Gamble { get; } = new();

    public static void Release()
    {
        if (_released)
            return;
        _released = true;
        Gamble.Dispose();
        Flasks.Dispose();
        Macros.Dispose();
        Automation.Dispose();
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        _mutex = new Mutex(true, MutexName, out bool created);
        if (!created)
        {
            Shutdown();
            return;
        }

        _ownsMutex = true;
        base.OnStartup(e);
        var window = new MainWindow();
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Release();
        if (_ownsMutex)
        {
            _mutex?.ReleaseMutex();
            _ownsMutex = false;
        }

        _mutex?.Dispose();
        _mutex = null;
        base.OnExit(e);
    }
}
