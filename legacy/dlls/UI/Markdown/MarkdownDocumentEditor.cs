using System.ComponentModel;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using PoE.dlls.Style;
using PoE.dlls.UI.Markdown;

namespace PoE.dlls.UI.Markdown
{
    public sealed class MarkdownDocumentEditor : UserControl
    {
        private static readonly Font EditorFont = new("Segoe UI", 12F, FontStyle.Regular, GraphicsUnit.Point);

        private readonly Panel _surface;
        private readonly WebView2 _preview;
        private readonly FlatTextBox _editor;
        private readonly Label _statusLabel;

        // The WinForms wrapper only copies Visible into Controller.IsVisible from
        // OnVisibleChanged. Hiding a tab or minimizing the form does not raise that,
        // so the controller is updated directly.
        private static readonly FieldInfo? ControllerField = typeof(WebView2).GetField(
            "_coreWebView2Controller",
            BindingFlags.Instance | BindingFlags.NonPublic);

        private string _markdown = string.Empty;
        private string? _renderedMarkdown;
        private bool _isEditing;
        private bool _webViewReady;
        private bool _shellReady;
        private bool _shellNavigating;
        private bool _awaitingShell;
        private bool _exitEditScheduled;
        private bool _updatingActivity;
        private bool _suspendInFlight;
        private bool _webViewStartRequested;
        private bool _renderWanted;
        private int _contentGeneration;
        private Form? _hostForm;
        private TabControl? _hostTabs;
        private FormWindowState _hostWindowState;

        public MarkdownDocumentEditor()
        {
            BackColor = StaticColors.BackGround;

            _surface = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = StaticColors.BackGround,
            };

            _preview = new WebView2
            {
                Dock = DockStyle.Fill,
                DefaultBackgroundColor = StaticColors.BackGround,
            };
            _preview.DoubleClick += (_, _) => EnterEditMode();

            _editor = new FlatTextBox
            {
                Dock = DockStyle.Fill,
                Visible = false,
                Font = EditorFont,
            };
            _editor._textBox.Multiline = true;
            _editor._textBox.AcceptsTab = true;
            _editor._textBox.WordWrap = true;
            _editor._textBox.ScrollBars = ScrollBars.Vertical;
            _editor._textBox.BorderStyle = BorderStyle.None;
            _editor._textBox.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Escape)
                {
                    e.SuppressKeyPress = true;
                    ExitEditMode();
                }
            };
            _editor._textBox.Leave += (_, _) => ScheduleExitEditIfFocusLeft();

            _statusLabel = new Label
            {
                Dock = DockStyle.Bottom,
                Height = 22,
                Text = "Preview — double-click to edit. Copy uses plain text.",
                ForeColor = StaticColors.TabControlForeGround,
                BackColor = StaticColors.BackGround,
                Font = new Font("Segoe UI", 9F),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(4, 0, 0, 0),
            };

            _surface.Controls.Add(_preview);
            _surface.Controls.Add(_editor);

            Controls.Add(_surface);
            Controls.Add(_statusLabel);
        }

        public event EventHandler? MarkdownChanged;

        public bool IsEditing => _isEditing;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string Markdown
        {
            get => _isEditing ? _editor._textBox.Text : _markdown;
            set
            {
                if (_isEditing)
                    ExitEditMode(commit: true);

                _markdown = value ?? string.Empty;
                if (_webViewReady && !_isEditing)
                    RefreshPreview();
            }
        }

        public void CommitEdit()
        {
            if (_isEditing)
                ExitEditMode(commit: true);
        }

        public void EnterEditMode()
        {
            if (_isEditing || ReadOnly)
                return;

            _isEditing = true;
            _exitEditScheduled = false;
            _editor._textBox.Text = _markdown;

            ShowEditorSurface();
            _statusLabel.Text = "Edit — Esc or click outside to save.";
            _editor._textBox.Focus();
            _editor._textBox.Select(_editor._textBox.TextLength, 0);
        }

        public void RefreshPreview()
        {
            if (!_webViewReady || _isEditing || _preview.CoreWebView2 is null)
                return;

            if (!_shellReady)
            {
                EnsureShell();
                return;
            }

            ApplyPreviewContent();
        }

        public void AttachHints(ToolTip toolTip, string editorHint, string copyChipHint)
        {
            toolTip.SetToolTip(_surface, editorHint);
            toolTip.SetToolTip(_preview, editorHint);
            toolTip.SetToolTip(_editor, editorHint);
            toolTip.SetToolTip(_statusLabel, $"{editorHint} {copyChipHint}");
        }

        [DefaultValue(false)]
        public bool ReadOnly { get; set; }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            AttachHosts();
        }

        protected override void OnParentChanged(EventArgs e)
        {
            base.OnParentChanged(e);
            AttachHosts();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            SyncWebViewWithVisibility();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                DetachHosts();

            base.Dispose(disposing);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (_isEditing && keyData == Keys.Escape)
            {
                ExitEditMode();
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private async void InitializeWebView()
        {
            try
            {
                await _preview.EnsureCoreWebView2Async();
                _preview.CoreWebView2.Settings.IsStatusBarEnabled = false;
                _preview.CoreWebView2.Settings.AreDefaultContextMenusEnabled = true;
                _preview.CoreWebView2.Settings.IsZoomControlEnabled = false;
                _preview.CoreWebView2.WebMessageReceived += (_, args) =>
                {
                    string raw = args.TryGetWebMessageAsString();
                    if (string.Equals(raw, "edit", StringComparison.Ordinal))
                    {
                        BeginInvoke(EnterEditMode);
                        return;
                    }

                    if (raw.StartsWith('{'))
                        HandlePreviewWebMessage(raw);
                };

                _preview.CoreWebView2.NavigationStarting += (_, args) =>
                {
                    if (_shellReady)
                        args.Cancel = true;
                };
                _preview.CoreWebView2.NavigationCompleted += (_, args) => Preview_NavigationCompleted(args);

                _webViewReady = true;
                AttachHosts();
                RefreshPreview();
                UpdateWebViewActivity();
            }
            catch (Exception)
            {
                _statusLabel.Text = "Preview unavailable — install WebView2 Runtime to render notes.";
            }
        }

        private void Preview_NavigationCompleted(CoreWebView2NavigationCompletedEventArgs args)
        {
            if (IsDisposed || !_awaitingShell)
                return;

            _awaitingShell = false;
            _shellNavigating = false;
            if (!args.IsSuccess)
                return;

            _shellReady = true;
            _renderedMarkdown = null;
            ApplyPreviewContent();
            UpdateWebViewActivity();
        }

        private void EnsureShell()
        {
            if (_shellReady || _shellNavigating || _preview.CoreWebView2 is null)
                return;

            _shellNavigating = true;
            _awaitingShell = true;
            _preview.CoreWebView2.NavigateToString(MarkdownHtmlRenderer.ToPreviewDocument(_markdown));
        }

        private async void ApplyPreviewContent()
        {
            if (!_shellReady || _isEditing || IsDisposed || _preview.CoreWebView2 is null)
                return;

            if (string.Equals(_renderedMarkdown, _markdown, StringComparison.Ordinal))
                return;

            string markdown = _markdown;
            string script = PreviewContentScript(MarkdownHtmlRenderer.ToPreviewBody(markdown));
            int generation = ++_contentGeneration;
            _renderedMarkdown = markdown;

            try
            {
                await _preview.ExecuteScriptAsync(script);
            }
            catch (Exception ex) when (ex is InvalidOperationException or COMException or ObjectDisposedException)
            {
                if (generation == _contentGeneration)
                    _renderedMarkdown = null;
                return;
            }

            if (generation != _contentGeneration || IsDisposed)
                return;

            if (!ShouldRenderPreview())
                SuspendPreview();
        }

        private static string PreviewContentScript(string bodyHtml)
        {
            string json = JsonSerializer.Serialize(bodyHtml);
            return $"(()=>{{const n=document.getElementById('{MarkdownHtmlRenderer.ContentElementId}');if(n)n.innerHTML={json};}})()";
        }

        private void HandlePreviewWebMessage(string raw)
        {
            try
            {
                using var doc = System.Text.Json.JsonDocument.Parse(raw);
                if (!string.Equals(doc.RootElement.GetProperty("type").GetString(), "copy", StringComparison.Ordinal))
                    return;

                string? text = doc.RootElement.GetProperty("text").GetString();
                if (string.IsNullOrEmpty(text))
                    return;

                if (InvokeRequired)
                    BeginInvoke(() => CopyPreviewText(text));
                else
                    CopyPreviewText(text);
            }
            catch (System.Text.Json.JsonException)
            {
            }
        }

        private static void CopyPreviewText(string text)
        {
            try
            {
                Clipboard.SetText(text);
            }
            catch (Exception)
            {
            }
        }

        private void ShowEditorSurface()
        {
            _editor.Visible = true;
            _editor.Dock = DockStyle.Fill;
            _editor.BringToFront();
            UpdateWebViewActivity();
        }

        private void ShowPreviewSurface()
        {
            _editor.Visible = false;
            _preview.Enabled = true;
            _preview.BringToFront();
            UpdateWebViewActivity();
        }

        private void AttachHosts()
        {
            Form? form = FindForm();
            TabControl? tabs = FindTabControl();
            if (ReferenceEquals(form, _hostForm) && ReferenceEquals(tabs, _hostTabs))
                return;

            DetachHosts();
            _hostForm = form;
            _hostTabs = tabs;
            if (_hostForm != null)
            {
                _hostWindowState = _hostForm.WindowState;
                _hostForm.Resize += HostForm_Resize;
                _hostForm.VisibleChanged += HostForm_VisibleChanged;
            }

            if (_hostTabs != null)
                _hostTabs.SelectedIndexChanged += HostTabs_SelectedIndexChanged;

            UpdateWebViewActivity();
        }

        private void DetachHosts()
        {
            if (_hostForm != null)
            {
                _hostForm.Resize -= HostForm_Resize;
                _hostForm.VisibleChanged -= HostForm_VisibleChanged;
                _hostForm = null;
            }

            if (_hostTabs != null)
            {
                _hostTabs.SelectedIndexChanged -= HostTabs_SelectedIndexChanged;
                _hostTabs = null;
            }
        }

        private TabControl? FindTabControl()
        {
            for (Control? control = Parent; control != null; control = control.Parent)
            {
                if (control is TabControl tabs)
                    return tabs;
            }

            return null;
        }

        private TabPage? FindTabPage()
        {
            for (Control? control = Parent; control != null; control = control.Parent)
            {
                if (control is TabPage page)
                    return page;
            }

            return null;
        }

        private void HostForm_Resize(object? sender, EventArgs e)
        {
            if (IsDisposed || _hostForm is null || _hostForm.WindowState == _hostWindowState)
                return;

            _hostWindowState = _hostForm.WindowState;
            UpdateWebViewActivity();
        }

        private void HostForm_VisibleChanged(object? sender, EventArgs e)
        {
            if (!IsDisposed)
                UpdateWebViewActivity();
        }

        private void HostTabs_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (!IsDisposed)
                SyncWebViewWithVisibility();
        }

        private void SyncWebViewWithVisibility()
        {
            if (IsDisposed)
                return;

            bool render = ShouldRenderPreview();
            if (render)
                EnsureWebViewStarted();

            if (!_webViewReady || render == _renderWanted)
                return;

            _renderWanted = render;
            UpdateWebViewActivity();
        }

        private void EnsureWebViewStarted()
        {
            if (_webViewStartRequested || IsDisposed)
                return;

            _webViewStartRequested = true;
            InitializeWebView();
        }

        private bool ShouldRenderPreview()
        {
            if (_isEditing || IsDisposed)
                return false;

            Form? form = _hostForm ?? FindForm();
            if (form is null || !form.Visible || form.WindowState == FormWindowState.Minimized)
                return false;

            TabPage? page = FindTabPage();
            TabControl? tabs = _hostTabs ?? page?.Parent as TabControl;
            if (page != null && tabs != null && tabs.SelectedTab != page)
                return false;

            return true;
        }

        private void UpdateWebViewActivity()
        {
            if (_updatingActivity || !_webViewReady || IsDisposed || _preview.CoreWebView2 is null)
                return;

            _updatingActivity = true;
            try
            {
                bool render = ShouldRenderPreview();
                _renderWanted = render;
                SetPreviewRendered(render);
                if (!render)
                    return;

                if (_preview.CoreWebView2.IsSuspended)
                    _preview.CoreWebView2.Resume();

                ApplyPreviewContent();
            }
            finally
            {
                _updatingActivity = false;
            }
        }

        private void SetPreviewRendered(bool render)
        {
            if (ControllerField?.GetValue(_preview) is CoreWebView2Controller controller)
            {
                try
                {
                    controller.IsVisible = render;
                }
                catch (Exception ex) when (ex is COMException or InvalidOperationException or ObjectDisposedException)
                {
                }
            }

            if (_preview.Visible != render)
                _preview.Visible = render;
        }

        private async void SuspendPreview()
        {
            if (_suspendInFlight || IsDisposed || !_webViewReady)
                return;

            CoreWebView2? core = _preview.CoreWebView2;
            if (core is null || core.IsSuspended)
                return;

            _suspendInFlight = true;
            try
            {
                await core.TrySuspendAsync();
            }
            catch (Exception ex) when (ex is COMException or InvalidOperationException or ObjectDisposedException)
            {
            }
            finally
            {
                _suspendInFlight = false;
            }

            if (!IsDisposed && ShouldRenderPreview() && _preview.CoreWebView2 is { IsSuspended: true })
                _preview.CoreWebView2.Resume();
        }

        private void ScheduleExitEditIfFocusLeft()
        {
            if (!_isEditing || _exitEditScheduled)
                return;

            _exitEditScheduled = true;
            BeginInvoke(ExitEditIfFocusLeft);
        }

        private void ExitEditIfFocusLeft()
        {
            _exitEditScheduled = false;

            if (!_isEditing)
                return;

            if (_editor._textBox.Focused)
                return;

            ExitEditMode();
        }

        private void ExitEditMode(bool commit = true)
        {
            if (!_isEditing)
                return;

            _exitEditScheduled = false;
            string next = commit ? _editor._textBox.Text : _markdown;
            bool changed = commit && !string.Equals(next, _markdown, StringComparison.Ordinal);

            _isEditing = false;
            ShowPreviewSurface();
            _statusLabel.Text = "Preview — double-click to edit. Copy uses plain text.";

            if (!commit)
                return;

            _markdown = next;
            RefreshPreview();

            if (changed)
                MarkdownChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
