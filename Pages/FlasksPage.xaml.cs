using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Controls;
using PoE.Automation;
using PoE.Config;

namespace PoE.Pages;

public partial class FlasksPage : UserControl
{
    public FlasksPage(UserConfig config)
    {
        InitializeComponent();
        Flasks = Build(config.Flasks);
        DataContext = this;
    }

    public IReadOnlyList<string> FlaskTypes { get; } = ["HP", "MP", "Utility", "Tincture"];

    public IReadOnlyList<FlaskSlotView> Flasks { get; }

    private static IReadOnlyList<FlaskSlotView> Build(Dictionary<string, FlaskConfig>? flasks)
    {
        flasks ??= [];
        var slots = new List<FlaskSlotView>(5);
        for (var i = 1; i <= 5; i++)
        {
            var key = i.ToString();
            flasks.TryGetValue(key, out var flask);
            slots.Add(new FlaskSlotView(key, flask));
        }

        return slots;
    }
}

public sealed class FlaskSlotView : INotifyPropertyChanged
{
    private readonly FlaskConfig? _flask;
    private string _displayKey;
    private int _percent;
    private bool _keyValid;

    public FlaskSlotView(string slot, FlaskConfig? flask)
    {
        Slot = slot;
        _flask = flask;
        Active = flask?.Active ?? false;
        FlaskType = string.IsNullOrWhiteSpace(flask?.FlaskType) ? "HP" : flask.FlaskType;
        _percent = flask?.Percent ?? 0;

        var raw = flask?.Key ?? slot;
        if (KeyBinding.TryResolveStored(raw, out var send, out var display))
        {
            SendKey = send;
            _displayKey = display;
            _keyValid = true;
            if (_flask != null)
                _flask.Key = send;
        }
        else
        {
            SendKey = raw;
            _displayKey = raw;
            _keyValid = false;
        }
    }

    public string Slot { get; }

    public bool Active { get; }

    public string FlaskType { get; }

    public string SendKey { get; private set; }

    public string DisplayKey
    {
        get => _displayKey;
        private set
        {
            if (_displayKey == value)
                return;
            _displayKey = value;
            OnPropertyChanged();
        }
    }

    public bool KeyValid
    {
        get => _keyValid;
        private set
        {
            if (_keyValid == value)
                return;
            _keyValid = value;
            OnPropertyChanged();
        }
    }

    public int Percent
    {
        get => _percent;
        set
        {
            if (_percent == value)
                return;
            _percent = value;
            if (_flask != null)
                _flask.Percent = value;
            OnPropertyChanged();
        }
    }

    public void ApplyKey(string send, string display)
    {
        SendKey = send;
        DisplayKey = display;
        KeyValid = true;
        if (_flask != null)
            _flask.Key = send;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
