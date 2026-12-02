using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using PoE.Automation;
using PoE.Config;
using PoE.GameData;
using PoE.Notes;

namespace PoE.Pages;

public partial class SettingsPage : UserControl
{
    private readonly UserConfig _config;

    public SettingsPage(UserConfig config)
    {
        _config = config;
        InitializeComponent();
        var mods = config.Modifiers ?? new ModifiersConfig();
        var flasks = config.FlaskControls ?? new FlaskControlsConfig();
        var game = config.GameData ?? new GameDataConfig();

        GambleStart.Text = mods.GamblerStart;
        GambleStop.Text = mods.GamblerStop;
        GamblePosition.Text = mods.GetCoorinatesKey;
        GambleDelay.Text = mods.Delay.ToString(CultureInfo.InvariantCulture);
        GambleSpeed.Text = mods.Speed.ToString("0.##", CultureInfo.InvariantCulture);

        FlaskRegister.Text = flasks.RegisterKey;
        FlaskDrink.Text = flasks.DrinkKey;
        FlaskStop.Text = flasks.StopKey;
        FlaskPoll.Text = flasks.Delay.ToString(CultureInfo.InvariantCulture);
        FlaskKey.Text = flasks.KeyPressDelay.ToString(CultureInfo.InvariantCulture);
        FlaskHpMp.Text = flasks.HpMpCooldown.ToString(CultureInfo.InvariantCulture);
        FlaskUtility.Text = flasks.UtilityCooldown.ToString(CultureInfo.InvariantCulture);
        FlaskTincture.Text = flasks.TinctureCooldown.ToString(CultureInfo.InvariantCulture);

        GameFolder.Text = game.GameFolderPath;
        var cached = GameDataSession.CachedCount();
        var count = cached > 0 ? cached : game.ModCacheEntryCount;
        ModCacheStatus.Text = count > 0
            ? $"{count.ToString(CultureInfo.InvariantCulture)} modifier names available."
            : "No cached mod list yet. Set the game folder and click Refresh mod list.";
        ProcessName.Text = config.EffectiveProcessName;
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Game folder",
            InitialDirectory = GameFolder.Text,
        };
        if (dialog.ShowDialog() != true)
            return;
        GameFolder.Text = dialog.FolderName;
        _config.GameData ??= new GameDataConfig();
        _config.GameData.GameFolderPath = dialog.FolderName;
        UserConfigFile.UpdateGameFolder(dialog.FolderName);
    }

    private async void RefreshMods_Click(object sender, RoutedEventArgs e)
    {
        if (GameDataSession.Refresh.IsRefreshRunning)
            return;

        var folder = GameFolder.Text.Trim();
        _config.GameData ??= new GameDataConfig();
        _config.GameData.GameFolderPath = folder;
        RefreshMods.IsEnabled = false;
        RefreshMods.Content = "Refreshing…";
        ModCacheStatus.Text = "Refreshing mod cache…";

        var result = await Task.Run(() =>
        {
            try
            {
                return GameDataSession.Refresh.Refresh(folder);
            }
            catch (Exception ex)
            {
                return PoE.dlls.GameData.GameDataRefreshResult.Fail(ex.Message);
            }
        });

        if (result.Success)
        {
            var refreshed = DateTime.UtcNow;
            _config.GameData.ModCacheEntryCount = result.EntryCount;
            _config.GameData.ModCacheRefreshedUtc = refreshed;
            UserConfigFile.UpdateGameData(folder, result.EntryCount, refreshed);
            if (!string.IsNullOrEmpty(result.EldritchSheet))
                EldritchNoteStore.Write(_config, result.EldritchSheet, result.GameVersion);
        }

        ModCacheStatus.Text = result.Message;
        RefreshMods.Content = "Refresh mod list";
        RefreshMods.IsEnabled = true;
    }

    private void Hotkey_Captured(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBox box)
            return;
        if (!KeyBinding.TryResolveStored(box.Text, out var send, out _))
            return;

        var mods = _config.Modifiers ??= new ModifiersConfig();
        var flasks = _config.FlaskControls ??= new FlaskControlsConfig();
        if (box == GambleStart)
        {
            mods.GamblerStart = send;
            App.Gamble.SetStartKey(send);
        }
        else if (box == GambleStop)
        {
            mods.GamblerStop = send;
            App.Gamble.SetStopKey(send);
        }
        else if (box == GamblePosition)
        {
            mods.GetCoorinatesKey = send;
            App.Automation.SetCoordinateKey(send);
        }
        else if (box == FlaskRegister)
        {
            flasks.RegisterKey = send;
            App.Flasks.SetRegisterKey(send);
        }
        else if (box == FlaskDrink)
        {
            flasks.DrinkKey = send;
            App.Flasks.SetDrinkKey(send);
        }
        else if (box == FlaskStop)
        {
            flasks.StopKey = send;
            App.Flasks.SetStopKey(send);
        }

        if (box == FlaskRegister || box == FlaskDrink || box == FlaskStop)
            UserConfigFile.UpdateFlaskControls(flasks);
        else
            UserConfigFile.UpdateGambleSettings(mods);
    }

    private void GambleNumber_LostFocus(object sender, RoutedEventArgs e)
    {
        var mods = _config.Modifiers ??= new ModifiersConfig();
        var delayOk = TryInt(GambleDelay, out var delay);
        var speedOk = TryDouble(GambleSpeed, out var speed);
        if (delayOk)
            mods.Delay = delay;
        if (speedOk)
            mods.Speed = speed;
        if (delayOk || speedOk)
            UserConfigFile.UpdateGambleSettings(mods);
    }

    private void FlaskNumber_LostFocus(object sender, RoutedEventArgs e)
    {
        var flasks = _config.FlaskControls ??= new FlaskControlsConfig();
        var changed = false;
        if (TryInt(FlaskPoll, out var poll))
        {
            flasks.Delay = poll;
            changed = true;
        }
        if (TryInt(FlaskKey, out var key))
        {
            flasks.KeyPressDelay = key;
            changed = true;
        }
        if (TryInt(FlaskHpMp, out var hp))
        {
            flasks.HpMpCooldown = hp;
            changed = true;
        }
        if (TryInt(FlaskUtility, out var utility))
        {
            flasks.UtilityCooldown = utility;
            changed = true;
        }
        if (TryInt(FlaskTincture, out var tincture))
        {
            flasks.TinctureCooldown = tincture;
            changed = true;
        }
        if (!changed)
            return;
        App.Flasks.ApplyTiming();
        UserConfigFile.UpdateFlaskControls(flasks);
    }

    private void ProcessName_LostFocus(object sender, RoutedEventArgs e)
    {
        var entered = ProcessName.Text.Trim();
        var stored = string.IsNullOrEmpty(entered)
            ? ""
            : PoE.dlls.Automation.InputSimulatorHost.NormalizeForStorage(entered);
        _config.InputProcessName = stored;
        ProcessName.Text = PoE.dlls.Automation.InputSimulatorHost.ResolveProcessName(stored);
        App.Automation.Input.Configure(stored);
        App.Macros.ConfigureProcess(stored);
        App.Flasks.ConfigureProcess(stored);
        App.Gamble.ConfigureProcess(stored);
        UserConfigFile.UpdateInputProcessName(stored);
        App.Macros.RefreshStatus();
    }

    private static bool TryInt(TextBox box, out int value)
    {
        var ok = int.TryParse(box.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value)
            || int.TryParse(box.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out value);
        box.Foreground = ok
            ? (Brush)box.FindResource("TextBrush")
            : (Brush)box.FindResource("OffBrush");
        return ok;
    }

    private static bool TryDouble(TextBox box, out double value)
    {
        var ok = double.TryParse(box.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            || double.TryParse(box.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out value);
        box.Foreground = ok
            ? (Brush)box.FindResource("TextBrush")
            : (Brush)box.FindResource("OffBrush");
        return ok;
    }
}
