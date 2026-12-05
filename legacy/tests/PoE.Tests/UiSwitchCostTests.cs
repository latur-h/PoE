using System.Diagnostics;
using System.Text;
using System.Runtime.ExceptionServices;
using PoE.dlls.Gamble;
using PoE.dlls.Gamble.UI;
using PoE.dlls.Macros.UI;
using PoE.dlls.Settings.Macros;
using PoE.dlls.Settings.Mods;
using PoE.dlls.Style;
using Xunit;
using Xunit.Abstractions;

namespace PoE.Tests
{
    public class UiSwitchCostTests
    {
        private const int RulesPerPreset = 8;
        private const int PresetsPerMode = 2;
        private const int RoleComboWidth = 88;

        private readonly ITestOutputHelper _output;

        public UiSwitchCostTests(ITestOutputHelper output) => _output = output;

        [Fact]
        public void Tab_and_mode_switches_record_rebuild_layout_and_paint()
        {
            string report = RunOnSta(CollectReport);
            _output.WriteLine(report);
            Console.WriteLine(report);

            Assert.Contains("Alt -> Chaos", report, StringComparison.Ordinal);
            Assert.Contains("role-combo changes:", report, StringComparison.Ordinal);
            Assert.Contains("visible rule rows:", report, StringComparison.Ordinal);
        }

        private static string CollectReport()
        {
            var modifiers = CreateModifiers();
            GambleType current = GambleType.Alt;
            var rules = new GambleRulesPanel(null, () => current);
            var macros = new MacrosPanel();
            var macroSettings = CreateMacroSettings();

            using var form = new Form
            {
                Text = "switch-cost",
                ShowInTaskbar = false,
                StartPosition = FormStartPosition.Manual,
                Location = new Point(40, 40),
                ClientSize = new Size(960, 640),
                AutoScaleMode = AutoScaleMode.Font,
            };

            var tabs = new TabControl { Dock = DockStyle.Fill };
            var gamblePage = new TabPage("Gamble") { BackColor = StaticColors.BackGround };
            var macrosPage = new TabPage("Macros") { BackColor = StaticColors.BackGround };
            rules.Dock = DockStyle.Fill;
            macros.Dock = DockStyle.Fill;
            gamblePage.Controls.Add(rules);
            macrosPage.Controls.Add(macros);
            tabs.TabPages.Add(gamblePage);
            tabs.TabPages.Add(macrosPage);
            form.Controls.Add(tabs);

            var probe = new SwitchProbe();
            var report = new StringBuilder();
            report.AppendLine($"scale: {PresetsPerMode} presets x {RulesPerPreset} rules x {Enum.GetValues<GambleType>().Length} modes");

            form.Show();
            Pump(50);
            probe.Hook(form);

            SwitchTo(GambleType.Alt);
            long preloadMs = Time(() => rules.PreloadPresetsWithContent(modifiers));
            macros.PreloadProfilesWithContent(macroSettings);
            macros.Bind(macroSettings.BuildProfiles[0], macroSettings);
            Pump(250);
            form.Refresh();
            probe.Hook(form);

            int controlsAfterPreload = CountControls(form);
            report.AppendLine($"preload gamble views: {preloadMs} ms");
            report.AppendLine($"controls in the form after preload: {controlsAfterPreload}");
            report.AppendLine($"rule rows created: {CountRuleRows(form, actuallyVisible: false)}");
            report.AppendLine();

            probe.Reset();
            long paintOnlyMs = Time(() =>
            {
                rules.Invalidate(true);
                rules.Update();
            });
            report.AppendLine("warm gamble tab, paint only (Invalidate + Update, no mode change)");
            report.AppendLine(probe.Format(paintOnlyMs));
            report.AppendLine();

            probe.Reset();
            List<GambleRuleRow> chaosRulesBefore = modifiers.GetActivePreset(GambleType.Chaos).Rules;
            long chaosBindMs = Time(() => SwitchTo(GambleType.Chaos));
            string chaosBind = probe.Format(chaosBindMs);
            int chaosRoleComboChanges = probe.RoleComboChanges;
            bool chaosRulesReplaced = !ReferenceEquals(chaosRulesBefore, modifiers.GetActivePreset(GambleType.Chaos).Rules);
            int visibleAfterChaos = CountRuleRows(form, actuallyVisible: true);
            probe.Reset();
            long chaosPaintMs = Time(() => form.Refresh());
            report.AppendLine("Alt -> Chaos (same role list, both presets already built)");
            report.AppendLine("  bind " + chaosBind.TrimStart());
            report.AppendLine("  paint " + probe.Format(chaosPaintMs).TrimStart());
            report.AppendLine($"  active preset rules list replaced: {chaosRulesReplaced}");
            report.AppendLine($"  visible rule rows: {visibleAfterChaos} (one preset is {RulesPerPreset})");
            report.AppendLine();

            foreach (GambleType type in Enum.GetValues<GambleType>())
            {
                if (type == GambleType.Chaos)
                    continue;

                SwitchTo(type);
            }

            form.Refresh();
            int visibleAfterTour = CountRuleRows(form, actuallyVisible: true);
            int createdAfterTour = CountRuleRows(form, actuallyVisible: false);
            report.AppendLine("after Bind of every mode");
            report.AppendLine($"  rule rows created: {createdAfterTour}");
            report.AppendLine($"  visible rule rows: {visibleAfterTour} (one showing preset would be {RulesPerPreset})");
            report.AppendLine();

            probe.Reset();
            long returnBindMs = Time(() => SwitchTo(GambleType.Alt));
            string returnBind = probe.Format(returnBindMs);
            probe.Reset();
            long returnPaintMs = Time(() => form.Refresh());
            int returnPaintedControls = probe.PaintedControls;
            report.AppendLine("Chaos -> Alt after every mode was opened");
            report.AppendLine("  bind " + returnBind.TrimStart());
            report.AppendLine("  paint " + probe.Format(returnPaintMs).TrimStart());
            report.AppendLine($"  visible rule rows: {CountRuleRows(form, actuallyVisible: true)}");
            report.AppendLine();

            probe.Reset();
            long toMacrosMs = Time(() => tabs.SelectedTab = macrosPage);
            string toMacros = probe.Format(toMacrosMs);
            Pump(250);
            probe.Reset();
            long macrosPaintMs = Time(() => form.Refresh());
            report.AppendLine("tab Gamble -> Macros");
            report.AppendLine("  select " + toMacros.TrimStart());
            report.AppendLine("  paint " + probe.Format(macrosPaintMs).TrimStart());
            report.AppendLine();

            probe.Reset();
            long toGambleMs = Time(() => tabs.SelectedTab = gamblePage);
            string toGamble = probe.Format(toGambleMs);
            probe.Reset();
            long gamblePaintMs = Time(() => form.Refresh());
            report.AppendLine("tab Macros -> Gamble");
            report.AppendLine("  select " + toGamble.TrimStart());
            report.AppendLine("  paint " + probe.Format(gamblePaintMs).TrimStart());
            int visibleOnGambleTab = CountRuleRows(form, actuallyVisible: true);
            report.AppendLine($"  visible rule rows while the gamble tab is showing: {visibleOnGambleTab}");
            report.AppendLine();

            probe.Reset();
            Size before = form.ClientSize;
            long resizeMs = Time(() => form.ClientSize = new Size(before.Width + 80, before.Height + 40));
            Pump(50);
            string resizeLine = probe.Format(resizeMs);
            probe.Reset();
            long resizePaintMs = Time(() => form.Refresh());
            report.AppendLine("form resize +80 x +40 while Gamble is selected");
            report.AppendLine("  resize " + resizeLine.TrimStart());
            report.AppendLine("  paint " + probe.Format(resizePaintMs).TrimStart());

            probe.Unhook();
            form.Close();

            string text = report.ToString();
            Assert.True(
                !chaosRulesReplaced
                && chaosRoleComboChanges == 0
                && visibleAfterChaos == RulesPerPreset
                && visibleAfterTour == RulesPerPreset
                && visibleOnGambleTab == RulesPerPreset
                && returnPaintedControls < 180,
                text);
            return text;

            void SwitchTo(GambleType type)
            {
                current = type;
                modifiers.GambleType = type;
                GambleModeStore store = modifiers.GetModeStore(type);
                rules.PurgeViewsExcept(type, store.Presets);
                rules.Bind(modifiers.GetActivePreset(type));
                probe.Hook(form);
            }
        }

        private static UIModifiers CreateModifiers()
        {
            var modifiers = new UIModifiers();
            foreach (GambleType type in Enum.GetValues<GambleType>())
            {
                GambleModeStore store = modifiers.GetModeStore(type);
                store.Presets =
                [
                    MakePreset(GamblePreset.DefaultName),
                    MakePreset("Second"),
                ];
                store.ActivePresetName = GamblePreset.DefaultName;
            }

            return modifiers;
        }

        private static GamblePreset MakePreset(string name)
        {
            var preset = new GamblePreset { Name = name };
            for (int i = 0; i < RulesPerPreset; i++)
            {
                preset.Rules.Add(new GambleRuleRow
                {
                    Role = RuleRole.Required,
                    Tier = 1,
                    ItemTypeFilter = "Claw",
                    Content = $"added life {i}",
                });
            }

            return preset;
        }

        private static MacroSettings CreateMacroSettings()
        {
            var settings = new MacroSettings
            {
                BuildProfiles =
                [
                    MakeProfile("Alpha"),
                    MakeProfile("Beta"),
                ],
            };
            settings.GlobalProfile.Triggers.Add(new MacroTrigger { TriggerKey = "A", FireSequence = "1" });
            return settings;
        }

        private static MacroProfile MakeProfile(string name)
        {
            var profile = new MacroProfile { Name = name };
            for (int i = 0; i < 6; i++)
                profile.Triggers.Add(new MacroTrigger { TriggerKey = "A", FireSequence = $"{i + 1}" });

            return profile;
        }

        private static int CountRuleRows(Control root, bool actuallyVisible)
        {
            int count = 0;
            Walk(root);
            return count;

            void Walk(Control control)
            {
                if (control is Panel && IsRoleRow(control) && (!actuallyVisible || IsShown(control)))
                    count++;

                foreach (Control child in control.Controls)
                    Walk(child);
            }
        }

        private static bool IsRoleRow(Control control) =>
            control.Controls.OfType<FlatComboBox>().Any(combo => combo.Left == 0 && combo.Width == RoleComboWidth);

        private static bool IsShown(Control control)
        {
            for (Control? node = control; node is not null; node = node.Parent)
            {
                if (!node.Visible)
                    return false;
            }

            return true;
        }

        private static int CountControls(Control root)
        {
            int count = 1;
            foreach (Control child in root.Controls)
                count += CountControls(child);

            return count;
        }

        private static long Time(Action action)
        {
            var watch = Stopwatch.StartNew();
            action();
            watch.Stop();
            return watch.ElapsedMilliseconds;
        }

        private static void Pump(int milliseconds)
        {
            long end = Environment.TickCount64 + milliseconds;
            while (Environment.TickCount64 < end)
                Application.DoEvents();
        }

        private static string RunOnSta(Func<string> action)
        {
            string? report = null;
            Exception? failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    report = action();
                }
                catch (Exception ex)
                {
                    failure = ex;
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();
            if (!thread.Join(TimeSpan.FromMinutes(2)))
                throw new TimeoutException("UI switch probe did not finish within 2 minutes.");

            if (failure is not null)
                ExceptionDispatchInfo.Capture(failure).Throw();

            return report ?? string.Empty;
        }

        private sealed class SwitchProbe
        {
            private readonly HashSet<Control> _hooked = [];
            private readonly HashSet<Control> _resized = [];
            private readonly HashSet<Control> _laidOut = [];
            private readonly HashSet<Control> _painted = [];
            private readonly HashSet<ComboBox> _roleCombosChanged = [];
            private int _paint;
            private int _layout;
            private int _resize;
            private int _visibleChanged;
            private int _roleComboChanges;

            public int Paint => _paint;
            public int RoleComboChanges => _roleComboChanges;
            public int ResizedControls => _resized.Count;
            public int LaidOutControls => _laidOut.Count;
            public int PaintedControls => _painted.Count;

            public void Reset()
            {
                _paint = 0;
                _layout = 0;
                _resize = 0;
                _visibleChanged = 0;
                _roleComboChanges = 0;
                _resized.Clear();
                _laidOut.Clear();
                _painted.Clear();
                _roleCombosChanged.Clear();
            }

            public void Hook(Control root) => Walk(root);

            public void Unhook()
            {
                foreach (Control control in _hooked)
                {
                    control.Paint -= OnPaint;
                    control.Layout -= OnLayout;
                    control.Resize -= OnResize;
                    control.VisibleChanged -= OnVisibleChanged;
                    control.ControlAdded -= OnControlAdded;
                    if (control is FlatComboBox combo)
                        combo.SelectedIndexChanged -= OnRoleComboChanged;
                }

                _hooked.Clear();
            }

            public string Format(long elapsedMs) =>
                $"  {elapsedMs} ms | paints: {_paint} on {_painted.Count} controls | layouts: {_layout} on {_laidOut.Count} | resizes: {_resize} on {_resized.Count} | visible-changed: {_visibleChanged} | role-combo changes: {_roleComboChanges} on {_roleCombosChanged.Count} combos";

            private void Walk(Control control)
            {
                if (_hooked.Add(control))
                {
                    control.Paint += OnPaint;
                    control.Layout += OnLayout;
                    control.Resize += OnResize;
                    control.VisibleChanged += OnVisibleChanged;
                    control.ControlAdded += OnControlAdded;
                    if (control is FlatComboBox combo && combo.Left == 0 && combo.Width == RoleComboWidth)
                        combo.SelectedIndexChanged += OnRoleComboChanged;
                }

                foreach (Control child in control.Controls)
                    Walk(child);
            }

            private void OnControlAdded(object? sender, ControlEventArgs e)
            {
                if (e.Control is not null)
                    Walk(e.Control);
            }

            private void OnPaint(object? sender, PaintEventArgs e)
            {
                _paint++;
                if (sender is Control control)
                    _painted.Add(control);
            }

            private void OnLayout(object? sender, LayoutEventArgs e)
            {
                _layout++;
                if (sender is Control control)
                    _laidOut.Add(control);
            }

            private void OnResize(object? sender, EventArgs e)
            {
                _resize++;
                if (sender is Control control)
                    _resized.Add(control);
            }

            private void OnVisibleChanged(object? sender, EventArgs e) => _visibleChanged++;

            private void OnRoleComboChanged(object? sender, EventArgs e)
            {
                _roleComboChanges++;
                if (sender is ComboBox combo)
                    _roleCombosChanged.Add(combo);
            }
        }
    }
}
