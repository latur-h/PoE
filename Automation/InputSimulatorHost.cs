using Poss.Win.Automation.Input;

namespace PoE.Automation;

public sealed class InputSimulatorHost
{
    public const string DefaultProcessName = "PathOfExile.exe";

    private InputSimulator _simulator;

    public InputSimulatorHost()
    {
        _simulator = new InputSimulator(DefaultProcessName);
        EffectiveProcessName = DefaultProcessName;
    }

    public InputSimulator Simulator => _simulator;

    public string EffectiveProcessName { get; private set; }

    public void Configure(string? configuredProcessName)
    {
        var resolved = ToInputSimulatorArgument(configuredProcessName);
        if (string.Equals(resolved, EffectiveProcessName, StringComparison.OrdinalIgnoreCase))
            return;

        EffectiveProcessName = resolved;
        _simulator = new InputSimulator(resolved);
    }

    public static string ResolveProcessName(string? configuredProcessName) =>
        ToInputSimulatorArgument(configuredProcessName);

    public static string ToInputSimulatorArgument(string? configuredProcessName)
    {
        if (string.IsNullOrWhiteSpace(configuredProcessName))
            return DefaultProcessName;

        var trimmed = configuredProcessName.Trim();
        if (trimmed.StartsWith("exe ", StringComparison.OrdinalIgnoreCase))
            trimmed = trimmed[4..].Trim();

        var exeIndex = trimmed.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        if (exeIndex >= 0)
            trimmed = trimmed[..exeIndex].Trim();

        if (string.IsNullOrEmpty(trimmed))
            return DefaultProcessName;

        return trimmed + ".exe";
    }
}
