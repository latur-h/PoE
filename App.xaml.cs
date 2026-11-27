using System.Windows;
using PoE.Automation;
using PoE.Flasks;
using PoE.Gamble;
using PoE.Macros;

namespace PoE;

public partial class App : Application
{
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

    protected override void OnExit(ExitEventArgs e)
    {
        Release();
        base.OnExit(e);
    }
}
