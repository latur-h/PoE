using System.Runtime.InteropServices;
using PoE.dlls.Gamble;
using PoE.dlls.Gamble.Modifiers;
using PoE.dlls.GameData;
using PoE.dlls.Settings.Mods;
using PoE.dlls.Style;

namespace PoE.dlls.Gamble.UI
{
    public sealed class GambleRulesPanel : UserControl
    {
        private const int RowHeight = 36;
        private const int HeaderHeight = 28;
        private const int AddBarHeight = 36;
        private const int ColumnGap = 7;
        private const int RoleColumnWidth = 88;
        private const int TypeColumnX = RoleColumnWidth + ColumnGap;
        private const int TypeColumnWidth = 121;
        private const int InfluenceColumnX = TypeColumnX + TypeColumnWidth + ColumnGap;
        private const int InfluenceColumnWidth = 158;
        private const int TierColumnX = InfluenceColumnX;
        private const int TierColumnWidth = 59;
        private const int EldritchContentColumnX = InfluenceColumnX + InfluenceColumnWidth + ColumnGap;

        private static int ContentColumnX(bool eldritch) =>
            eldritch ? EldritchContentColumnX : TierColumnX + TierColumnWidth + ColumnGap;

        private readonly Panel _header;
        private readonly Label _headerRole;
        private readonly Label _headerType;
        private readonly Label _headerInfluence;
        private readonly Label _headerTier;
        private readonly Label _headerContent;

        private static readonly Font UiFont = new("Segoe UI", 12F, FontStyle.Regular, GraphicsUnit.Point);

        private readonly Panel _scrollPanel;
        private readonly Panel _rowsHost;
        private readonly Button _addButton;
        private readonly List<GambleRuleRowControl> _rows = [];

        private GamblePreset? _visiblePreset;
        private bool _suppressEvents;
        private bool _inLayout;
        private bool _relayoutScheduled;
        private readonly ModSuggestionService? _modSuggestions;
        private readonly Func<GambleType>? _getGambleType;

        public GambleRulesPanel(ModSuggestionService? modSuggestions = null, Func<GambleType>? getGambleType = null)
        {
            _modSuggestions = modSuggestions;
            _getGambleType = getGambleType;
            BackColor = StaticColors.BackGround;
            Font = UiFont;

            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = HeaderHeight,
                BackColor = StaticColors.BackGround,
            };

            _header = header;
            _headerRole = CreateHeaderLabel("Role", 0, RoleColumnWidth);
            _headerType = CreateHeaderLabel("Item type", TypeColumnX, TypeColumnWidth);
            _headerInfluence = CreateHeaderLabel("Influence", InfluenceColumnX, InfluenceColumnWidth);
            _headerTier = CreateHeaderLabel("Tier", TierColumnX, TierColumnWidth);
            _headerContent = CreateHeaderLabel("Modifier content", ContentColumnX(false), 287);

            header.Controls.Add(_headerRole);
            header.Controls.Add(_headerType);
            header.Controls.Add(_headerInfluence);
            header.Controls.Add(_headerTier);
            header.Controls.Add(_headerContent);

            _addButton = new Button
            {
                Dock = DockStyle.Bottom,
                Height = AddBarHeight,
                Text = "+ Add rule",
                FlatStyle = FlatStyle.Flat,
                BackColor = StaticColors.BackGround,
                ForeColor = StaticColors.ForeGround,
                Cursor = Cursors.Hand,
                TabStop = false,
            };
            _addButton.FlatAppearance.BorderColor = StaticColors.ForeGround;
            _addButton.Click += (_, _) => AddRow(CreateDefaultRow());

            _rowsHost = new Panel
            {
                AutoSize = false,
                Location = new Point(0, 0),
                Width = 0,
                Height = 0,
                BackColor = StaticColors.BackGround,
            };

            _scrollPanel = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = StaticColors.BackGround,
            };
            _scrollPanel.Controls.Add(_rowsHost);
            _scrollPanel.Resize += (_, _) => LayoutActiveView();
            _scrollPanel.Layout += (_, _) => OnScrollPanelLayout();
            _scrollPanel.HandleCreated += (_, _) => DisableHorizontalScroll();

            Controls.Add(_scrollPanel);
            Controls.Add(_addButton);
            Controls.Add(header);
        }

        public void RefreshGambleTypeLayout()
        {
            GambleType type = GetGambleType();
            bool eldritch = type == GambleType.Eldritch;
            bool roleVisible = RuleRoleMapper.IsRoleColumnVisible(type);
            _headerRole.Visible = roleVisible;
            _headerType.Visible = true;
            _headerInfluence.Visible = eldritch;
            _headerTier.Visible = !eldritch;
            _headerContent.Location = new Point(ContentColumnX(eldritch), 4);

            foreach (GambleRuleRowControl row in _rows)
            {
                row.ApplyGambleType(type);
                row.ApplyEldritchMode(eldritch);
                if (_modSuggestions is not null)
                    SpawnTagAutocomplete.SetEldritchArmourScope(row.TypeFilterTextBox, () => eldritch);
            }

            LayoutActiveView();
        }

        private GambleType GetGambleType() => _getGambleType?.Invoke() ?? GambleType.Alt;

        private GambleRuleRow CreateDefaultRow()
        {
            var row = new GambleRuleRow();
            if (IsEldritchMode())
                row.EldritchInfluence = EldritchInfluence.SearingExarch;

            return row;
        }

        private bool IsEldritchMode() => _getGambleType?.Invoke() == GambleType.Eldritch;

        public void Bind(GamblePreset preset)
        {
            if (_visiblePreset is not null && !ReferenceEquals(_visiblePreset, preset))
                Commit();

            ShowPreset(preset);
        }

        public void PreloadPresetsWithContent(UIModifiers modifiers)
        {
            _ = modifiers;
        }

        public void PurgeViewsExcept(GambleType type, IEnumerable<GamblePreset> keepPresets)
        {
            _ = type;
            _ = keepPresets;
        }

        public void PurgeViewsExcept(IEnumerable<GamblePreset> keepPresets)
        {
            _ = keepPresets;
        }

        public void DropPresetView(GambleType type, GamblePreset preset)
        {
            if (ReferenceEquals(_visiblePreset, preset) && GetGambleType() == type)
                _visiblePreset = null;
        }

        public void DropPresetView(GamblePreset preset) =>
            DropPresetView(GetGambleType(), preset);

        public void Commit()
        {
            if (_visiblePreset is null)
                return;

            _visiblePreset.Rules = _rows.Select(r => r.ToRule()).ToList();
        }

        private void ShowPreset(GamblePreset preset)
        {
            GambleType type = GetGambleType();
            _visiblePreset = preset;
            bool redrawSuspended = BeginRedrawPause();
            _rowsHost.SuspendLayout();
            _suppressEvents = true;
            try
            {
                while (_rows.Count > preset.Rules.Count)
                    DestroyRow(_rows[^1]);

                for (int i = 0; i < preset.Rules.Count; i++)
                {
                    if (i < _rows.Count)
                        _rows[i].Load(preset.Rules[i], type);
                    else
                    {
                        CreateRowControl(_rowsHost, preset.Rules[i], _rows, type);
                        AttachRowSuggestions(_rows[i]);
                    }
                }

                ApplyModeChrome(type);
            }
            finally
            {
                _suppressEvents = false;
                _rowsHost.ResumeLayout(false);
                EndRedrawPause(redrawSuspended);
            }

            LayoutActiveView();
        }

        private void ApplyModeChrome(GambleType type)
        {
            bool eldritch = type == GambleType.Eldritch;
            _headerRole.Visible = RuleRoleMapper.IsRoleColumnVisible(type);
            _headerType.Visible = true;
            _headerInfluence.Visible = eldritch;
            _headerTier.Visible = !eldritch;
            Point contentAt = new Point(ContentColumnX(eldritch), 4);
            if (_headerContent.Location != contentAt)
                _headerContent.Location = contentAt;
        }

        private bool BeginRedrawPause()
        {
            if (!IsHandleCreated)
                return false;

            SendMessage(Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
            return true;
        }

        private void EndRedrawPause(bool paused)
        {
            if (!paused || !IsHandleCreated)
                return;

            SendMessage(Handle, WM_SETREDRAW, new IntPtr(1), IntPtr.Zero);
            Invalidate(true);
        }

        private void AddRow(GambleRuleRow rule)
        {
            if (_visiblePreset is null || _rows.Count >= GambleModeLayout.MaxRules)
                return;

            CreateRowControl(_rowsHost, rule, _rows, GetGambleType());
            AttachRowSuggestions(_rows[^1]);
            LayoutActiveView();

            if (!_suppressEvents)
                _visiblePreset.Rules = _rows.Select(r => r.ToRule()).ToList();

            ScrollToBottom();
        }

        private GambleRuleRowControl CreateRowControl(
            Panel host,
            GambleRuleRow rule,
            List<GambleRuleRowControl> rows,
            GambleType modeType)
        {
            var row = new GambleRuleRowControl(rule, modeType);
            row.RemoveRequested += (_, _) => RemoveRow(row);
            row.Changed += (_, _) =>
            {
                if (!_suppressEvents && _visiblePreset is not null)
                    _visiblePreset.Rules = _rows.Select(r => r.ToRule()).ToList();
            };

            rows.Add(row);
            host.Controls.Add(row);

            return row;
        }

        private void AttachRowSuggestions(GambleRuleRowControl row)
        {
            if (_modSuggestions is null)
                return;

            SpawnTagAutocomplete.Attach(
                row.TypeFilterTextBox,
                _modSuggestions,
                onFilterChanged: () => ModSuggestionAutocomplete.RequestRefresh(row.ContentTextBox),
                useEldritchArmourScope: () => GetGambleType() == GambleType.Eldritch);

            ModSuggestionAutocomplete.Attach(
                row.ContentTextBox,
                _modSuggestions,
                () => ResolveSuggestionStrategy(row, GetGambleType()));
        }

        private static IModSuggestionStrategy ResolveSuggestionStrategy(GambleRuleRowControl row, GambleType type)
        {
            if (type == GambleType.Eldritch)
                return EldritchModSuggestionStrategy.For(row.GetEldritchInfluence(), row.GetItemTypeFilter());

            if (type is GambleType.Map or GambleType.MapExalt or GambleType.MapT17)
                return MapModSuggestionStrategy.Instance;

            return ItemModSuggestionStrategy.For(row.GetItemTypeFilter());
        }

        private void DestroyRow(GambleRuleRowControl row)
        {
            _rows.Remove(row);
            _rowsHost.Controls.Remove(row);
            row.Dispose();
        }

        private void RemoveRow(GambleRuleRowControl row)
        {
            int index = _rows.IndexOf(row);
            if (index < 0)
                return;

            DestroyRow(row);
            LayoutActiveView();

            if (_visiblePreset is not null && !_suppressEvents)
                _visiblePreset.Rules = _rows.Select(r => r.ToRule()).ToList();
        }

        private void LayoutActiveView()
        {
            if (_inLayout)
                return;

            _inLayout = true;
            try
            {
                LayoutRows();
            }
            finally
            {
                _inLayout = false;
            }
        }

        private void OnScrollPanelLayout()
        {
            if (_inLayout)
                return;

            int width = GetViewportWidth();
            if (width > 0 && width != _rowsHost.Width)
                LayoutActiveView();
        }

        private void ScheduleViewportRelayout()
        {
            if (!IsHandleCreated || _relayoutScheduled)
                return;

            _relayoutScheduled = true;
            BeginInvoke(() =>
            {
                _relayoutScheduled = false;
                int width = GetViewportWidth();
                if (width > 0 && width != _rowsHost.Width)
                    LayoutActiveView();
            });
        }

        private void LayoutRows()
        {
            int width = GetViewportWidth();
            ApplyRowLayout(width);

            int contentHeight = Math.Max(RowHeight, _rows.Count * RowHeight);
            _rowsHost.Height = contentHeight;

            if (contentHeight <= _scrollPanel.ClientSize.Height)
            {
                Point scroll = _scrollPanel.AutoScrollPosition;
                if (scroll.X != 0 || scroll.Y != 0)
                    _scrollPanel.AutoScrollPosition = new Point(0, 0);
            }

            int widthAfter = GetViewportWidth();
            if (widthAfter != _rowsHost.Width)
                ApplyRowLayout(widthAfter);

            ScheduleViewportRelayout();
        }

        private int GetViewportWidth() => Math.Max(0, _scrollPanel.ClientSize.Width);

        private void ApplyRowLayout(int rowWidth)
        {
            _rowsHost.Width = rowWidth;

            for (int i = 0; i < _rows.Count; i++)
            {
                var location = new Point(0, i * RowHeight);
                if (_rows[i].Location != location)
                    _rows[i].Location = location;
                _rows[i].SetWidth(rowWidth);
            }
        }

        private void DisableHorizontalScroll()
        {
            _scrollPanel.HorizontalScroll.Enabled = false;
            _scrollPanel.HorizontalScroll.Visible = false;
        }

        private void ScrollToBottom()
        {
            _scrollPanel.AutoScrollPosition = new Point(0, _rowsHost.Height);
        }

        private static Label CreateHeaderLabel(string text, int x, int width) =>
            new()
            {
                AutoSize = false,
                Location = new Point(x, 4),
                Size = new Size(width, 21),
                Text = text,
                ForeColor = StaticColors.ForeGround,
                BackColor = StaticColors.BackGround,
                Font = UiFont,
            };

        private const int WM_SETREDRAW = 0x000B;

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private sealed class GambleRuleRowControl : Panel
        {
            private static readonly string[] InfluenceLabels =
            [
                "Searing Exarch",
                "Eater of Worlds",
            ];

            private GambleType _modeType;
            private GambleRuleRow _rule;
            private readonly FlatComboBox _role;
            private readonly FlatTextBox _typeFilter;
            private readonly FlatComboBox _influence;
            private readonly FlatTextBox _tier;
            private readonly FlatTextBox _content;
            private readonly Label _remove;

            public event EventHandler? RemoveRequested;
            public event EventHandler? Changed;

            public GambleRuleRowControl(GambleRuleRow rule, GambleType modeType)
            {
                _modeType = modeType;
                _rule = rule;
                BackColor = StaticColors.BackGround;
                Height = 34;

                _role = new FlatComboBox
                {
                    Location = new Point(0, 2),
                    Size = new Size(RoleColumnWidth, 30),
                    Font = UiFont,
                    DropDownStyle = ComboBoxStyle.DropDownList,
                };
                _role.SelectedIndexChanged += (_, _) =>
                {
                    RuleRole role = GetSelectedRole();
                    _rule.Priority = RuleRoleMapper.ToPriority(_modeType, role);
                    Changed?.Invoke(this, EventArgs.Empty);
                };

                _typeFilter = CreateTextBox(new Point(TypeColumnX, 2), new Size(TypeColumnWidth, 30), HorizontalAlignment.Left);
                _typeFilter._textBox.Text = ModSpawnTagDisplay.GetDisplayName(rule.ItemTypeFilter);
                _typeFilter._textBox.TextChanged += (_, _) =>
                {
                    _rule.ItemTypeFilter = _typeFilter._textBox.Text;
                    Changed?.Invoke(this, EventArgs.Empty);
                };

                _influence = new FlatComboBox
                {
                    Location = new Point(InfluenceColumnX, 2),
                    Size = new Size(InfluenceColumnWidth, 30),
                    Font = UiFont,
                };
                _influence.Items.AddRange(InfluenceLabels);
                _influence.SelectedIndex = rule.EldritchInfluence == EldritchInfluence.EaterOfWorlds ? 1 : 0;

                _tier = CreateTextBox(new Point(TierColumnX, 2), new Size(TierColumnWidth, 30), HorizontalAlignment.Center);
                _tier._textBox.Text = rule.Tier.ToString();
                _tier._textBox.KeyUp += (_, _) =>
                {
                    if (TryParseTier(_tier._textBox))
                        _rule.Tier = int.Parse(_tier._textBox.Text);
                    Changed?.Invoke(this, EventArgs.Empty);
                };

                _content = CreateTextBox(new Point(ContentColumnX(false), 2), new Size(287, 30), HorizontalAlignment.Left);
                _content._textBox.Text = rule.Content;
                _content._textBox.KeyUp += (_, _) =>
                {
                    _rule.Content = _content._textBox.Text;
                    Changed?.Invoke(this, EventArgs.Empty);
                };

                _influence.SelectedIndexChanged += (_, _) =>
                {
                    _rule.EldritchInfluence = _influence.SelectedIndex == 1
                        ? EldritchInfluence.EaterOfWorlds
                        : EldritchInfluence.SearingExarch;
                    Changed?.Invoke(this, EventArgs.Empty);
                    if (_modeType == GambleType.Eldritch)
                        ModSuggestionAutocomplete.RequestRefresh(_content._textBox);
                };

                _remove = new Label
                {
                    AutoSize = true,
                    Text = "×",
                    Font = new Font("Segoe UI", 14F, FontStyle.Regular, GraphicsUnit.Point),
                    ForeColor = StaticColors.ForeGround,
                    BackColor = Color.Transparent,
                    Location = new Point(565, 5),
                    Cursor = Cursors.Hand,
                    TabStop = false,
                };
                _remove.Click += (_, _) => RemoveRequested?.Invoke(this, EventArgs.Empty);

                Controls.Add(_role);
                Controls.Add(_typeFilter);
                Controls.Add(_influence);
                Controls.Add(_tier);
                Controls.Add(_content);
                Controls.Add(_remove);

                ApplyGambleType(_modeType);
                ApplyEldritchMode(_modeType == GambleType.Eldritch);
            }

            internal void Load(GambleRuleRow rule, GambleType type)
            {
                _rule = rule;
                _modeType = type;
                SetText(_typeFilter._textBox, ModSpawnTagDisplay.GetDisplayName(rule.ItemTypeFilter));
                SetText(_tier._textBox, rule.Tier.ToString());
                SetText(_content._textBox, rule.Content);
                int influence = rule.EldritchInfluence == EldritchInfluence.EaterOfWorlds ? 1 : 0;
                if (_influence.SelectedIndex != influence)
                    _influence.SelectedIndex = influence;
                ApplyGambleType(type);
                ApplyEldritchMode(type == GambleType.Eldritch);
            }

            private static void SetText(TextBox textBox, string value)
            {
                if (!string.Equals(textBox.Text, value, StringComparison.Ordinal))
                    textBox.Text = value;
            }

            internal void ApplyGambleType(GambleType type)
            {
                bool roleVisible = RuleRoleMapper.IsRoleColumnVisible(type);
                _role.Visible = roleVisible;
                if (!roleVisible)
                    return;

                ConfigureRoleCombo(type);
            }

            private void ConfigureRoleCombo(GambleType type)
            {
                IReadOnlyList<RuleRole> roles = RuleRoleMapper.GetRolesForMode(type);
                if (!RoleListAlreadyShown(roles))
                {
                    _role.BeginUpdate();
                    try
                    {
                        _role.Items.Clear();
                        foreach (RuleRole role in roles)
                            _role.Items.Add(RuleRoleMapper.GetDisplayName(role));
                    }
                    finally
                    {
                        _role.EndUpdate();
                    }
                }

                SelectRole(RuleRoleMapper.FromPriority(type, _rule.Priority, _rule.Content));
            }

            private bool RoleListAlreadyShown(IReadOnlyList<RuleRole> roles)
            {
                if (_role.Items.Count != roles.Count)
                    return false;

                for (int i = 0; i < roles.Count; i++)
                {
                    if (!string.Equals(
                            _role.Items[i]?.ToString(),
                            RuleRoleMapper.GetDisplayName(roles[i]),
                            StringComparison.Ordinal))
                        return false;
                }

                return true;
            }

            private void SelectRole(RuleRole role)
            {
                string label = RuleRoleMapper.GetDisplayName(role);
                int index = _role.Items.IndexOf(label);
                if (index < 0)
                    index = 0;

                if (_role.SelectedIndex != index)
                    _role.SelectedIndex = index;
            }

            private RuleRole GetSelectedRole() =>
                RuleRoleMapper.FromDisplayName(_modeType, _role.SelectedItem?.ToString());

            internal EldritchInfluence GetEldritchInfluence() =>
                _influence.SelectedIndex == 1
                    ? EldritchInfluence.EaterOfWorlds
                    : EldritchInfluence.SearingExarch;

            internal string GetItemTypeFilter() =>
                ModSpawnTagFilter.Normalize(_typeFilter._textBox.Text) ?? string.Empty;

            internal TextBox TypeFilterTextBox => _typeFilter._textBox;

            internal void ApplyEldritchMode(bool eldritch)
            {
                _influence.Visible = eldritch;
                _influence.Location = new Point(InfluenceColumnX, 2);
                _tier.Visible = !eldritch;
                _content.Location = new Point(ContentColumnX(eldritch), 2);
            }

            internal TextBox ContentTextBox => _content._textBox;

            public GambleRuleRow ToRule()
            {
                GambleType type = _modeType;
                decimal priority = RuleRoleMapper.ToPriority(type, GetSelectedRole());

                int tier = _rule.Tier;
                if (int.TryParse(_tier._textBox.Text, out int parsedTier) && parsedTier > 0 && parsedTier < 10)
                    tier = parsedTier;

                return new GambleRuleRow
                {
                    Priority = priority,
                    ModifierType = ModifierType.Any,
                    ItemTypeFilter = ModSpawnTagFilter.Normalize(_typeFilter._textBox.Text) ?? string.Empty,
                    Tier = tier,
                    Content = _content._textBox.Text,
                    EldritchInfluence = _modeType == GambleType.Eldritch
                        ? (_influence.SelectedIndex == 1 ? EldritchInfluence.EaterOfWorlds : EldritchInfluence.SearingExarch)
                        : _rule.EldritchInfluence,
                };
            }

            public void SetWidth(int width)
            {
                const int removeReserve = 28;
                int contentWidth = Math.Max(59, width - _content.Left - removeReserve);
                var removeAt = new Point(Math.Max(0, width - _remove.Width - 4), 5);
                if (Width == width && _content.Width == contentWidth && _remove.Location == removeAt)
                    return;

                Width = width;
                _content.Width = contentWidth;
                _remove.Location = removeAt;
                _remove.BringToFront();
            }

            private static FlatTextBox CreateTextBox(Point location, Size size, HorizontalAlignment align)
            {
                return new FlatTextBox
                {
                    Location = location,
                    Size = size,
                    Font = UiFont,
                    TextAlign = align,
                };
            }

            private static bool TryParseTier(TextBox textBox)
            {
                if (int.TryParse(textBox.Text, out int value) && value > 0 && value < 10)
                {
                    textBox.ForeColor = StaticColors.ForeGround;
                    return true;
                }

                textBox.ForeColor = Color.Red;
                return false;
            }
        }
    }
}
