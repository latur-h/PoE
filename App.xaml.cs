using System.Windows;
using PoE.Automation;

namespace PoE;

public partial class App : Application
{
    public static AppAutomation Automation { get; } = new();

    protected override void OnExit(ExitEventArgs e)
    {
        Automation.Dispose();
        base.OnExit(e);
    }
}
