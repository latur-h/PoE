using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Web.WebView2.Core;
using PoE.Config;
using PoE.dlls.GameData;
using PoE.Notes;

namespace PoE.Pages;

public partial class NotesPage : UserControl
{
    private const int MaxProfiles = 100;

    private readonly NotesConfig _notes;
    private readonly List<NotesProfileConfig> _profiles;
    private bool _filling;
    private int _shown = -1;
    private bool _editing;
    private bool _webReady;
    private bool _previewPainted;
    private bool _noteNavigationStarted;
    private string _markdown = "";
    private string _sheetVersion = "";
    private string _compareVersion = "";
    private bool _compareTouched;

    public NotesPage(UserConfig config)
    {
        InitializeComponent();
        Preview.DefaultBackgroundColor = System.Drawing.Color.FromArgb(0x1E, 0x1F, 0x22);
        _notes = config.Notes ??= new NotesConfig();
        _profiles = _notes.Profiles;
        if (_profiles.Count == 0)
        {
            _profiles.Add(new NotesProfileConfig { Name = "Default" });
            _notes.ActiveProfileName = "Default";
        }

        var addedEldritch = EnsureEldritchNote();
        NotesProfileConfig? eldritch = _profiles.FirstOrDefault(IsEldritch);
        int sheetsBefore = eldritch?.Sheets?.Count ?? 0;
        if (eldritch != null)
            EldritchNoteStore.Normalize(eldritch);
        ApplyPinOrder();
        if (addedEldritch || (eldritch != null && eldritch.Sheets.Count != sheetsBefore))
            UserConfigFile.UpdateNotesProfiles(_notes.ActiveProfileName, _profiles);

        EldritchNoteStore.Changed += OnEldritchNoteChanged;
        Loaded += async (_, _) => await EnsurePreviewAsync();
        FillProfiles(_notes.ActiveProfileName);
        ShowSelected();
    }

    private async Task EnsurePreviewAsync()
    {
        if (_webReady)
            return;
        try
        {
            await Preview.EnsureCoreWebView2Async();
            Preview.CoreWebView2.Settings.IsStatusBarEnabled = false;
            Preview.CoreWebView2.Settings.AreDefaultContextMenusEnabled = true;
            Preview.CoreWebView2.Settings.IsZoomControlEnabled = false;
            Preview.CoreWebView2.WebMessageReceived += OnWebMessage;
            _webReady = true;
            if (!_editing)
                ShowDocument();
        }
        catch (Exception)
        {
            HideSkeleton();
            Status.Text = "Preview unavailable — install WebView2 Runtime to render notes.";
        }
    }

    private void ArmFirstDocument()
    {
        if (_previewPainted || _noteNavigationStarted || Preview.CoreWebView2 == null)
            return;
        Preview.CoreWebView2.NavigationStarting += OnNoteNavigationStarting;
        Preview.CoreWebView2.NavigationCompleted += OnFirstDocument;
    }

    private void OnNoteNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e) =>
        _noteNavigationStarted = true;

    private void OnFirstDocument(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (!_noteNavigationStarted || Preview.CoreWebView2 == null)
            return;
        Preview.CoreWebView2.NavigationStarting -= OnNoteNavigationStarting;
        Preview.CoreWebView2.NavigationCompleted -= OnFirstDocument;
        HideSkeleton();
    }

    private void HideSkeleton()
    {
        _previewPainted = true;
        PreviewSkeleton.Visibility = Visibility.Collapsed;
    }

    private void OnWebMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs args)
    {
        var raw = args.TryGetWebMessageAsString();
        if (string.Equals(raw, "edit", StringComparison.Ordinal))
        {
            Dispatcher.Invoke(EnterEdit);
            return;
        }

        if (!raw.StartsWith('{'))
            return;

        try
        {
            using var doc = JsonDocument.Parse(raw);
            if (!string.Equals(doc.RootElement.GetProperty("type").GetString(), "copy", StringComparison.Ordinal))
                return;
            var text = doc.RootElement.GetProperty("text").GetString();
            if (string.IsNullOrEmpty(text))
                return;
            Dispatcher.Invoke(() => Clipboard.SetText(text));
        }
        catch (JsonException)
        {
        }
    }

    private void ProfileBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_filling)
            return;
        CommitShown();
        ShowSelected();
        _notes.ActiveProfileName = CurrentName();
        UserConfigFile.UpdateNotesProfiles(_notes.ActiveProfileName, _profiles);
    }

    private void AddProfile_Click(object sender, RoutedEventArgs e)
    {
        if (_profiles.Count >= MaxProfiles)
            return;
        CommitShown();
        var name = ProfileNameWindow.Ask(
            Window.GetWindow(this),
            SuggestName(),
            candidate =>
            {
                if (string.IsNullOrWhiteSpace(candidate))
                    return "Name is required.";
                return _profiles.Any(profile => string.Equals(profile.Name, candidate, StringComparison.OrdinalIgnoreCase))
                    ? "That name is already in use."
                    : null;
            });
        if (name == null)
            return;

        _profiles.Add(new NotesProfileConfig { Name = name });
        _notes.ActiveProfileName = name;
        FillProfiles(name);
        ShowSelected();
        UserConfigFile.UpdateNotesProfiles(name, _profiles);
    }

    private void RenameProfile_Click(object sender, RoutedEventArgs e)
    {
        if (_shown < 0 || _shown >= _profiles.Count)
            return;
        CommitShown();
        var current = _profiles[_shown].Name ?? "";
        var name = ProfileNameWindow.Ask(
            Window.GetWindow(this),
            current,
            candidate =>
            {
                if (string.IsNullOrWhiteSpace(candidate))
                    return "Name is required.";
                if (string.Equals(candidate, current, StringComparison.OrdinalIgnoreCase))
                    return null;
                return _profiles.Any(profile => string.Equals(profile.Name, candidate, StringComparison.OrdinalIgnoreCase))
                    ? "That name is already in use."
                    : null;
            },
            "Rename profile");
        if (name == null || string.Equals(name, current, StringComparison.Ordinal))
            return;

        _profiles[_shown].Name = name;
        _notes.ActiveProfileName = name;
        FillProfiles(name);
        UserConfigFile.UpdateNotesProfiles(name, _profiles);
    }

    private void PinProfile_Click(object sender, RoutedEventArgs e)
    {
        if (_shown < 0 || _shown >= _profiles.Count)
            return;
        CommitShown();
        var profile = _profiles[_shown];
        profile.Pinned = !profile.Pinned;
        _profiles.RemoveAt(_shown);
        if (profile.Pinned)
            _profiles.Insert(0, profile);
        else
        {
            var insert = _profiles.FindIndex(item => !item.Pinned);
            _profiles.Insert(insert < 0 ? _profiles.Count : insert, profile);
        }

        var name = profile.Name ?? "";
        _notes.ActiveProfileName = name;
        FillProfiles(name);
        ShowSelected();
        UserConfigFile.UpdateNotesProfiles(name, _profiles);
    }

    private void RemoveProfile_Click(object sender, RoutedEventArgs e)
    {
        if (_profiles.Count <= 1 || _shown < 0 || _shown >= _profiles.Count || IsEldritch(_profiles[_shown]))
            return;
        CommitShown();
        _profiles.RemoveAt(_shown);
        var active = _profiles[0].Name ?? "Default";
        _notes.ActiveProfileName = active;
        FillProfiles(active);
        ShowSelected();
        UserConfigFile.UpdateNotesProfiles(active, _profiles);
    }

    private void FillProfiles(string? select)
    {
        _filling = true;
        ProfileBox.Items.Clear();
        foreach (var profile in _profiles)
        {
            if (string.IsNullOrWhiteSpace(profile.Name))
                profile.Name = "Default";
            ProfileBox.Items.Add(profile);
        }

        var index = _profiles.FindIndex(profile => string.Equals(profile.Name, select, StringComparison.OrdinalIgnoreCase));
        ProfileBox.SelectedIndex = index >= 0 ? index : (_profiles.Count > 0 ? 0 : -1);
        _filling = false;
        UpdateProfileChrome();
    }

    private void ShowSelected()
    {
        _shown = ProfileBox.SelectedIndex;
        NotesProfileConfig? profile = _shown >= 0 && _shown < _profiles.Count ? _profiles[_shown] : null;
        if (profile != null && IsEldritch(profile))
            BindEldritch(profile);
        else
        {
            SetEldritchChrome(false);
            _markdown = profile?.Markdown ?? "";
        }

        UpdateProfileChrome();
        if (_editing)
        {
            Editor.Text = _markdown;
            return;
        }

        ShowDocument();
    }

    private void BindEldritch(NotesProfileConfig profile)
    {
        EldritchNoteStore.Normalize(profile);
        SetEldritchChrome(true);
        IReadOnlyList<string> versions = EldritchNoteStore.VersionsDescending(profile);
        if (string.IsNullOrEmpty(_sheetVersion) || !versions.Contains(_sheetVersion))
        {
            _sheetVersion = versions.FirstOrDefault() ?? "";
            _compareTouched = false;
        }

        if (!_compareTouched)
        {
            int index = versions.ToList().IndexOf(_sheetVersion);
            _compareVersion = index >= 0 && index + 1 < versions.Count ? versions[index + 1] : "";
        }
        else if (!string.IsNullOrEmpty(_compareVersion)
            && !string.Equals(_compareVersion, _sheetVersion, StringComparison.Ordinal)
            && !versions.Contains(_compareVersion))
        {
            _compareVersion = "";
        }

        _filling = true;
        VersionBox.Items.Clear();
        foreach (string version in versions)
            VersionBox.Items.Add(new SheetChoice(version));
        VersionBox.SelectedItem = new SheetChoice(_sheetVersion);
        CompareBox.Items.Clear();
        CompareBox.Items.Add(new SheetChoice(null));
        foreach (string version in versions)
        {
            if (!string.Equals(version, _sheetVersion, StringComparison.Ordinal))
                CompareBox.Items.Add(new SheetChoice(version));
        }

        CompareBox.SelectedItem = new SheetChoice(string.IsNullOrEmpty(_compareVersion) ? null : _compareVersion);
        _filling = false;
        _markdown = EldritchBody(profile);
        if (!_editing)
        {
            Status.Text = string.IsNullOrEmpty(_compareVersion)
                ? "Preview — double-click to edit. Copy uses plain text."
                : $"Comparing {EldritchNoteStore.Display(_sheetVersion)} with {EldritchNoteStore.Display(_compareVersion)}. Struck lines are not in {EldritchNoteStore.Display(_sheetVersion)}.";
        }
    }

    private string EldritchBody(NotesProfileConfig profile)
    {
        string selected = EldritchNoteStore.MarkdownFor(profile, _sheetVersion);
        if (string.IsNullOrEmpty(_compareVersion) || string.Equals(_compareVersion, _sheetVersion, StringComparison.Ordinal))
            return selected;

        return EldritchSheetDiff.Build(selected, EldritchNoteStore.MarkdownFor(profile, _compareVersion));
    }

    private void SetEldritchChrome(bool show)
    {
        Visibility visibility = show ? Visibility.Visible : Visibility.Collapsed;
        VersionLabel.Visibility = visibility;
        VersionBox.Visibility = visibility;
        CompareLabel.Visibility = visibility;
        CompareBox.Visibility = visibility;
    }

    private void VersionBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_filling || VersionBox.SelectedItem is not SheetChoice choice || choice.Version is null)
            return;
        _sheetVersion = choice.Version;
        _compareTouched = false;
        ShowSelected();
    }

    private void CompareBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_filling || CompareBox.SelectedItem is not SheetChoice choice || _shown < 0 || _shown >= _profiles.Count || !IsEldritch(_profiles[_shown]))
            return;
        _compareTouched = true;
        _compareVersion = choice.Version ?? "";
        _markdown = EldritchBody(_profiles[_shown]);
        if (!_editing)
        {
            Status.Text = string.IsNullOrEmpty(_compareVersion)
                ? "Preview — double-click to edit. Copy uses plain text."
                : $"Comparing {EldritchNoteStore.Display(_sheetVersion)} with {EldritchNoteStore.Display(_compareVersion)}. Struck lines are not in {EldritchNoteStore.Display(_sheetVersion)}.";
            ShowDocument();
        }
    }

    private bool EnsureEldritchNote()
    {
        if (_profiles.Any(IsEldritch))
            return false;

        var name = "Implicits";
        var used = _profiles.Select(profile => profile.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (used.Contains(name))
            name = "Eldritch implicits";
        var suffix = 2;
        while (used.Contains(name))
            name = $"Eldritch implicits {suffix++}";

        _profiles.Add(new NotesProfileConfig
        {
            Id = EldritchImplicitsNote.Id,
            Name = name,
            Markdown = EldritchImplicitsNote.Markdown,
            Sheets = [new EldritchSheetCopy { Version = "", Markdown = EldritchImplicitsNote.Markdown }],
        });
        return true;
    }

    private void ApplyPinOrder()
    {
        var ordered = _profiles
            .Select((profile, index) => (profile, index))
            .OrderByDescending(item => item.profile.Pinned)
            .ThenBy(item => item.index)
            .Select(item => item.profile)
            .ToList();
        _profiles.Clear();
        _profiles.AddRange(ordered);
    }

    private void UpdateProfileChrome()
    {
        var profile = _shown >= 0 && _shown < _profiles.Count ? _profiles[_shown] : null;
        if (ProfileBox.SelectedIndex >= 0 && ProfileBox.SelectedIndex < _profiles.Count)
            profile = _profiles[ProfileBox.SelectedIndex];

        RemoveProfile.IsEnabled = _profiles.Count > 1 && profile is not null && !IsEldritch(profile);
        AddProfile.IsEnabled = _profiles.Count < MaxProfiles;
        PinProfile.IsEnabled = profile is not null;
        PinProfile.ToolTip = profile?.Pinned == true ? "Unpin profile" : "Pin profile";
        PinProfile.Foreground = profile?.Pinned == true
            ? (System.Windows.Media.Brush)FindResource("AccentBrush")
            : (System.Windows.Media.Brush)FindResource("MutedBrush");
    }

    private static bool IsEldritch(NotesProfileConfig profile) =>
        string.Equals(profile.Id, EldritchImplicitsNote.Id, StringComparison.Ordinal);

    private void OnEldritchNoteChanged()
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.Invoke(OnEldritchNoteChanged);
            return;
        }

        bool viewing = _shown >= 0 && _shown < _profiles.Count && IsEldritch(_profiles[_shown]);
        _sheetVersion = "";
        _compareTouched = false;
        string select = CurrentName();
        if (viewing && _editing)
        {
            _editing = false;
            Editor.Visibility = Visibility.Collapsed;
            Preview.Visibility = Visibility.Visible;
            Status.Text = "Preview — double-click to edit. Copy uses plain text.";
        }

        FillProfiles(string.IsNullOrEmpty(select) ? _notes.ActiveProfileName : select);
        if (viewing)
            ShowSelected();
    }

    private string CurrentName() =>
        _shown >= 0 && _shown < _profiles.Count ? _profiles[_shown].Name ?? "" : "";

    private string SuggestName()
    {
        var names = _profiles.Select(profile => profile.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (var i = 2; i <= MaxProfiles + 1; i++)
        {
            var candidate = $"Profile {i}";
            if (!names.Contains(candidate))
                return candidate;
        }

        return "New profile";
    }

    private void Edit_Click(object sender, RoutedEventArgs e) => EnterEdit();

    private void Preview_Click(object sender, RoutedEventArgs e) => ExitEdit();

    private void Editor_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
            return;
        e.Handled = true;
        ExitEdit();
    }

    private void EnterEdit()
    {
        if (_editing)
            return;
        if (_shown >= 0 && _shown < _profiles.Count && IsEldritch(_profiles[_shown]) && !string.IsNullOrEmpty(_compareVersion))
        {
            _compareTouched = true;
            _compareVersion = "";
            _filling = true;
            CompareBox.SelectedItem = new SheetChoice(null);
            _filling = false;
            _markdown = EldritchNoteStore.MarkdownFor(_profiles[_shown], _sheetVersion);
        }

        _editing = true;
        Editor.Text = _markdown;
        Editor.Visibility = Visibility.Visible;
        Preview.Visibility = Visibility.Collapsed;
        PreviewSkeleton.Visibility = Visibility.Collapsed;
        Status.Text = "Edit — Esc or Preview to save.";
        Editor.Focus();
        Editor.CaretIndex = Editor.Text.Length;
    }

    private void ExitEdit()
    {
        if (_editing)
        {
            _markdown = Editor.Text;
            SaveShown(_markdown);
        }

        _editing = false;
        Editor.Visibility = Visibility.Collapsed;
        Preview.Visibility = Visibility.Visible;
        if (!_previewPainted)
            PreviewSkeleton.Visibility = Visibility.Visible;
        Status.Text = "Preview — double-click to edit. Copy uses plain text.";
        ShowDocument();
    }

    private void CommitShown()
    {
        if (!_editing || _shown < 0 || _shown >= _profiles.Count)
            return;
        SaveShown(Editor.Text);
    }

    private void SaveShown(string markdown)
    {
        if (_shown < 0 || _shown >= _profiles.Count)
            return;

        NotesProfileConfig profile = _profiles[_shown];
        if (IsEldritch(profile))
        {
            profile.Sheets ??= [];
            EldritchSheetCopy? sheet = profile.Sheets.FirstOrDefault(item =>
                string.Equals(item.Version, _sheetVersion, StringComparison.Ordinal));
            if (sheet is null)
            {
                sheet = new EldritchSheetCopy { Version = _sheetVersion };
                profile.Sheets.Add(sheet);
            }

            sheet.Markdown = markdown;
            EldritchNoteStore.Normalize(profile);
        }
        else
        {
            profile.Markdown = markdown;
        }

        UserConfigFile.UpdateNotesProfiles(_notes.ActiveProfileName, _profiles);
    }

    public void Release()
    {
        if (!_webReady)
            return;
        EldritchNoteStore.Changed -= OnEldritchNoteChanged;
        if (Preview.CoreWebView2 != null)
        {
            Preview.CoreWebView2.NavigationStarting -= OnNoteNavigationStarting;
            Preview.CoreWebView2.NavigationCompleted -= OnFirstDocument;
        }
        _webReady = false;
        Preview.Dispose();
    }

    private sealed class SheetChoice(string? version)
    {
        public string? Version { get; } = version;

        public override string ToString() => Version is null ? "Off" : EldritchNoteStore.Display(Version);

        public override bool Equals(object? obj) =>
            obj is SheetChoice other && string.Equals(Version, other.Version, StringComparison.Ordinal);

        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Version ?? "\u0001off");
    }

    private void ShowDocument()
    {
        if (!_webReady || Preview.CoreWebView2 == null || _editing)
            return;
        ArmFirstDocument();
        Preview.CoreWebView2.NavigateToString(NotesPreview.ToPreviewDocument(_markdown));
    }
}
