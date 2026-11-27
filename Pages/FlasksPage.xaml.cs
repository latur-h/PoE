using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using PoE.Automation;
using PoE.Config;

namespace PoE.Pages;

public partial class FlasksPage : UserControl
{
    private readonly IReadOnlyList<FlaskSlotView> _slots;
    private int _saveTicket;

    public FlasksPage(UserConfig config)
    {
        InitializeComponent();
        _slots = Build(config.Flasks ??= []);
        foreach (var slot in _slots)
            slot.Changed += OnSlotChanged;
        Flasks = _slots;
        DataContext = this;
        Unloaded += (_, _) => FlushSaves();
    }

    public IReadOnlyList<string> FlaskTypes { get; } = ["HP", "MP", "Utility", "Tincture"];

    public IReadOnlyList<FlaskSlotView> Flasks { get; }

    private void OnSlotChanged(FlaskSlotView slot)
    {
        if (slot.ResetRuntime && !slot.DeferSave)
            App.Flasks.Reload();

        if (slot.DeferSave)
        {
            var ticket = ++_saveTicket;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
            {
                if (ticket != _saveTicket)
                    return;
                FlushSaves();
            });
            return;
        }

        Save(slot);
    }

    private void FlushSaves()
    {
        _saveTicket++;
        var reload = false;
        foreach (var slot in _slots)
        {
            if (slot.Dirty && slot.ResetRuntime)
                reload = true;
            Save(slot);
        }

        if (reload)
            App.Flasks.Reload();
    }

    private static void Save(FlaskSlotView slot)
    {
        if (!slot.Dirty || slot.Source == null)
            return;
        UserConfigFile.UpdateFlaskSlot(slot.Slot, slot.Source);
        slot.ClearDirty();
    }

    private static IReadOnlyList<FlaskSlotView> Build(Dictionary<string, FlaskConfig> flasks)
    {
        var slots = new List<FlaskSlotView>(5);
        for (var i = 1; i <= 5; i++)
        {
            var key = i.ToString();
            if (!flasks.TryGetValue(key, out var flask) || flask == null)
            {
                flask = new FlaskConfig { Key = key, FlaskType = "HP" };
                flasks[key] = flask;
            }

            slots.Add(new FlaskSlotView(key, flask));
        }

        return slots;
    }
}

public sealed class FlaskSlotView : INotifyPropertyChanged
{
    private readonly FlaskConfig _flask;
    private string _displayKey;
    private string _flaskType;
    private int _percent;
    private bool _active;
    private bool _keyValid;
    private bool _ready;

    public FlaskSlotView(string slot, FlaskConfig flask)
    {
        Slot = slot;
        _flask = flask;
        _active = flask.Active;
        _flaskType = Canonical(flask.FlaskType) ?? (string.IsNullOrWhiteSpace(flask.FlaskType) ? "HP" : flask.FlaskType);
        _percent = flask.Percent;

        var raw = string.IsNullOrWhiteSpace(flask.Key) ? slot : flask.Key;
        if (KeyBinding.TryResolveStored(raw, out var send, out var display))
        {
            SendKey = send;
            _displayKey = display;
            _keyValid = true;
            flask.Key = send;
        }
        else
        {
            SendKey = raw;
            _displayKey = raw;
            _keyValid = false;
        }

        _ready = true;
    }

    public string Slot { get; }

    public FlaskConfig Source => _flask;

    public bool Dirty { get; private set; }

    public bool ResetRuntime { get; private set; }

    public bool DeferSave { get; private set; }

    public event Action<FlaskSlotView>? Changed;

    public bool Active
    {
        get => _active;
        set
        {
            if (_active == value)
                return;
            _active = value;
            _flask.Active = value;
            if (!value)
                ClearRegistration();
            OnPropertyChanged();
            Publish(resetRuntime: true, deferSave: false);
        }
    }

    public string FlaskType
    {
        get => _flaskType;
        set
        {
            var next = Canonical(value);
            if (next == null || next == _flaskType)
                return;
            _flaskType = next;
            _flask.FlaskType = next;
            ClearRegistration();
            OnPropertyChanged();
            OnPropertyChanged(nameof(PercentVisibility));
            Publish(resetRuntime: true, deferSave: false);
        }
    }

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
            _flask.Percent = value;
            OnPropertyChanged();
            Publish(resetRuntime: true, deferSave: true);
        }
    }

    public Visibility PercentVisibility =>
        _flaskType is "Utility" or "Tincture" ? Visibility.Collapsed : Visibility.Visible;

    public void ApplyKey(string send, string display)
    {
        SendKey = send;
        DisplayKey = display;
        KeyValid = true;
        if (_flask.Key == send)
            return;
        _flask.Key = send;
        Publish(resetRuntime: true, deferSave: false);
    }

    public void ClearDirty() => Dirty = false;

    public event PropertyChangedEventHandler? PropertyChanged;

    private void Publish(bool resetRuntime, bool deferSave)
    {
        if (!_ready)
            return;
        Dirty = true;
        ResetRuntime = resetRuntime;
        DeferSave = deferSave;
        Changed?.Invoke(this);
    }

    private void ClearRegistration()
    {
        _flask.IsRegistered = false;
        _flask.RegisteredTopArgb = 0;
        _flask.RegisteredBottomArgb = 0;
        _flask.RegisteredSampleArgb = [];
    }

    private static string? Canonical(string? type) => type?.Trim().ToUpperInvariant() switch
    {
        "HP" => "HP",
        "MP" => "MP",
        "UTILITY" => "Utility",
        "TINCTURE" => "Tincture",
        _ => null,
    };

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
