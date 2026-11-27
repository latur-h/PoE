using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using PoE.Automation;
using PoE.Config;
using PoE.GameData;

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
            mods.GamblerStart = send;
        else if (box == GambleStop)
            mods.GamblerStop = send;
        else if (box == GamblePosition)
        {
            mods.GetCoorinatesKey = send;
            App.Automation.SetCoordinateKey(send);
        }
        else if (box == FlaskRegister)
            flasks.RegisterKey = send;
        else if (box == FlaskDrink)
            flasks.DrinkKey = send;
        else if (box == FlaskStop)
            flasks.StopKey = send;
    }
}
