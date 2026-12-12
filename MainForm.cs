using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace MiniWebView2Browser;

public sealed class MainForm : Form
{
    private const string AppDataName = "MiniWebView2Browser";

    private readonly string _dataDir;
    private readonly string _settingsPath;
    private readonly string _scriptsDir;
    private readonly ScriptEngine _scriptEngine;
    private readonly AppSettings _settings;
    private CoreWebView2Environment? _env;
    private string? _scriptJs;
    private readonly Dictionary<string, string> _viewScriptTokens = new();

    private readonly Dictionary<string, BrowserTab> _tabs = new();
    private readonly Dictionary<string, WebView2> _views = new();
    private string? _activeTabId;
    private bool _closing;
    private bool _maximized;

    // 标题栏
    private readonly Panel _titleBar = new() { Dock = DockStyle.Top, Height = 38, BackColor = UiTheme.TitleBg };
    private readonly Label _titleLabel = new() { Text = "星轨浏览器", ForeColor = UiTheme.Text, Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold), BackColor = Color.Transparent, AutoSize = true, Location = new Point(48, 10) };
    private readonly FlatIconButton _minBtn = new("—", 30, false);
    private readonly FlatIconButton _maxBtn = new("□", 30, false);
    private readonly FlatIconButton _closeBtn = new("×", 30, false);

    // 标签栏
    private readonly Panel _tabStrip = new() { Dock = DockStyle.Top, Height = 44, BackColor = UiTheme.TabBarBg };
    private readonly FlowLayoutPanel _tabFlow = new() { Dock = DockStyle.Left, AutoScroll = false, WrapContents = false, Padding = new Padding(8, 4, 0, 0) };
    private readonly FlatIconButton _newTabBtn = new("+", 30, true) { Location = new Point(8, 7) };

    // 工具栏
    private readonly Panel _toolbar = new() { Dock = DockStyle.Top, Height = 52, BackColor = UiTheme.ToolbarBg };
    private readonly FlatIconButton _backBtn = new("←");
    private readonly FlatIconButton _forwardBtn = new("→");
    private readonly FlatIconButton _reloadBtn = new("↻");
    private readonly FlatIconButton _homeBtn = new("⌂");
    private readonly RoundPanel _addressHost = new() { Dock = DockStyle.Fill, Radius = 16, Margin = new Padding(0, 9, 0, 9), FillColor = UiTheme.Surface };
    private readonly TextBox _addressBox = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, BackColor = UiTheme.Surface, ForeColor = UiTheme.Text, Font = new Font("Microsoft YaHei UI", 10F), Margin = Padding.Empty };
    private readonly ComboBox _engineBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 96, FlatStyle = FlatStyle.Flat, BackColor = UiTheme.Surface, ForeColor = UiTheme.Text };
    private readonly FlatIconButton _menuBtn = new("☰");

    // 内容区 / 右侧抽屉
    private readonly Panel _content = new() { Dock = DockStyle.Fill, BackColor = UiTheme.WindowBg };
    private readonly Panel _drawer = new() { Dock = DockStyle.Right, Width = 246, BackColor = UiTheme.TitleBg, Visible = false };
    private readonly ToolStripStatusLabel _status = new() { Text = "就绪", ForeColor = UiTheme.Muted };

    public MainForm()
    {
        _dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppDataName);
        _settingsPath = Path.Combine(_dataDir, "settings.json");
        _scriptsDir = Path.Combine(_dataDir, "scripts");
        Directory.CreateDirectory(_dataDir);
        Directory.CreateDirectory(_scriptsDir);
        _settings = LoadSettings();
        _scriptEngine = new ScriptEngine(_scriptsDir);
        EnsureExampleScript();

        Text = "星轨浏览器";
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1280, 820);
        MinimumSize = new Size(860, 540);
        Font = new Font("Microsoft YaHei UI", 9F);
        FormBorderStyle = FormBorderStyle.None;
        BackColor = UiTheme.WindowBg;
        ForeColor = UiTheme.Text;
        Padding = new Padding(1); // 给圆角留边
        AllowDrop = false;

        BuildUi();
        ApplySettingsToUi();
        ApplyRoundedWindow();
        NewTab("about:blank");
        _ = InitializeEnvAsync();
    }

    // ---------- 圆角与窗口拖动 ----------
    private void ApplyRoundedWindow()
    {
        if (_maximized || Width <= 0 || Height <= 0)
        {
            Region = null;
            Padding = new Padding(0);
            return;
        }
        Region = UiTheme.RoundedRegion(Width, Height, 16);
        Padding = new Padding(1);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        ApplyRoundedWindow();
        _maxBtn.Text = _maximized ? "❐" : "□";
        // 标题栏按钮锚定到右上角
        _closeBtn.Location = new Point(Width - 50, 4);
        _maxBtn.Location = new Point(Width - 84, 4);
        _minBtn.Location = new Point(Width - 118, 4);
    }

    private const int WM_NCLBUTTONDOWN = 0x00A1;
    private const int HTCAPTION = 0x0002;
    [DllImport("user32.dll")] private static extern bool ReleaseCapture();
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    private void DragWindow(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        if (_maximized) return;
        ReleaseCapture();
        SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
    }

    // ---------- UI 构建 ----------
    private void BuildUi()
    {
        // 标题栏
        var logo = new Panel { Size = new Size(18, 18), Location = new Point(16, 10), BackColor = Color.Transparent };
        logo.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var b = new SolidBrush(UiTheme.Accent);
            e.Graphics.FillEllipse(b, 1, 1, 16, 16);
            using var p = new Pen(Color.White, 1.4f);
            for (int i = 0; i < 4; i++)
            {
                double a = i * Math.PI / 2;
                float x1 = 9 + (float)(Math.Cos(a) * 3), y1 = 9 + (float)(Math.Sin(a) * 3);
                float x2 = 9 + (float)(Math.Cos(a) * 6), y2 = 9 + (float)(Math.Sin(a) * 6);
                e.Graphics.DrawLine(p, x1, y1, x2, y2);
            }
        };
        _titleBar.Controls.Add(logo);
        _titleBar.Controls.Add(_titleLabel);
        _closeBtn.ForeColor = UiTheme.Danger;
        _minBtn.Click += (_, _) => WindowState = FormWindowState.Minimized;
        _maxBtn.Click += (_, _) => ToggleMaximize();
        _closeBtn.Click += (_, _) => Close();
        _titleBar.Controls.AddRange(new Control[] { _minBtn, _maxBtn, _closeBtn });
        _titleBar.MouseDown += (_, e) => DragWindow(e);
        _titleLabel.MouseDown += (_, e) => DragWindow(e);
        Controls.Add(_titleBar);

        // 标签栏
        _newTabBtn.Click += (_, _) => NewTab();
        _tabFlow.Dock = DockStyle.Fill;
        _tabFlow.Padding = new Padding(46, 4, 8, 0);
        _tabFlow.AutoScroll = true;
        _tabStrip.Controls.Add(_tabFlow);
        _newTabBtn.Location = new Point(8, 7);
        _tabStrip.Controls.Add(_newTabBtn);
        _newTabBtn.BringToFront();
        _tabStrip.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) DragWindow(e); };
        _tabFlow.MouseDown += (_, e) => { if (e.Button == MouseButtons.Middle) NewTab(); else if (e.Button == MouseButtons.Left) DragWindow(e); };
        Controls.Add(_tabStrip);

        // 工具栏：左（导航）/ 中（地址）/ 右（引擎 + 菜单）
        _backBtn.Location = new Point(8, 9);
        _forwardBtn.Location = new Point(46, 9);
        _reloadBtn.Location = new Point(84, 9);
        _homeBtn.Location = new Point(122, 9);
        _backBtn.Click += (_, _) => GoBack();
        _forwardBtn.Click += (_, _) => GoForward();
        _reloadBtn.Click += (_, _) => Reload();
        _homeBtn.Click += (_, _) => NavigateFromAddress(_settings.HomePage);
        var navHost = new Panel { Dock = DockStyle.Left, Width = 164, BackColor = Color.Transparent };
        navHost.Controls.AddRange(new Control[] { _backBtn, _forwardBtn, _reloadBtn, _homeBtn });

        _addressHost.Controls.Add(_addressBox);
        _addressBox.Margin = Padding.Empty;
        _addressBox.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { NavigateFromAddress(); e.SuppressKeyPress = true; }
        };
        var addressDock = new Panel { Dock = DockStyle.Fill, Padding = new Padding(6, 0, 6, 0), BackColor = Color.Transparent };
        addressDock.Controls.Add(_addressHost);

        foreach (var key in SearchEngines.Templates.Keys)
            _engineBox.Items.Add(EngineTextFromKey(key));
        _menuBtn.Click += (_, _) => _drawer.Visible = !_drawer.Visible;
        _engineBox.Location = new Point(6, 12);
        _menuBtn.Location = new Point(104, 9);
        var rightHost = new Panel { Dock = DockStyle.Right, Width = 142, BackColor = Color.Transparent };
        rightHost.Controls.Add(_engineBox);
        rightHost.Controls.Add(_menuBtn);

        _toolbar.Controls.Add(rightHost);
        _toolbar.Controls.Add(addressDock);
        _toolbar.Controls.Add(navHost);
        Controls.Add(_toolbar);

        // 内容区
        Controls.Add(_content);
        BuildDrawer();
        Controls.Add(_drawer);

        // 状态栏
        var statusStrip = new StatusStrip { BackColor = UiTheme.TitleBg, ForeColor = UiTheme.Muted, GripStyle = ToolStripGripStyle.Hidden };
        statusStrip.Items.Add(_status);
        Controls.Add(statusStrip);
    }

    private void BuildDrawer()
    {
        var header = new Label { Text = "菜单与脚本", Dock = DockStyle.Top, Height = 46, TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(16, 0, 0, 0), Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold), ForeColor = UiTheme.Text };
        _drawer.Controls.Add(header);
        var sep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = UiTheme.Border };
        _drawer.Controls.Add(sep);

        var stack = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(12, 14, 12, 0) };
        stack.Controls.Add(DrawerButton("脚本管理器...", UiTheme.Accent, OpenScriptManager));
        stack.Controls.Add(DrawerButton("重新载入脚本", UiTheme.Text, () => RefreshScripts(true)));
        stack.Controls.Add(DrawerButton("打开脚本目录", UiTheme.Text, () => OpenFolder(_scriptsDir)));
        var line = new Panel { Width = 210, Height = 1, BackColor = UiTheme.Border, Margin = new Padding(4, 10, 4, 10) };
        stack.Controls.Add(line);
        stack.Controls.Add(DrawerButton("新建标签页  Ctrl+T", UiTheme.Text, () => NewTab()));
        stack.Controls.Add(DrawerButton("关闭当前标签  Ctrl+W", UiTheme.Text, CloseCurrentTab));
        stack.Controls.Add(DrawerButton("刷新页面  F5", UiTheme.Text, Reload));
        stack.Controls.Add(DrawerButton("关于 星轨浏览器", UiTheme.Text, ShowAbout));
        _drawer.Controls.Add(stack);
    }

    private static Button DrawerButton(string text, Color color, Action onClick)
    {
        var b = new Button
        {
            Text = text,
            Width = 220,
            Height = 38,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.Transparent,
            ForeColor = color,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Microsoft YaHei UI", 9.5F),
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 2, 0, 2),
        };
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = UiTheme.SurfaceHover;
        b.FlatAppearance.MouseDownBackColor = UiTheme.Surface;
        b.Click += (_, _) => onClick();
        return b;
    }

    private void ToggleMaximize()
    {
        _maximized = !_maximized;
        WindowState = _maximized ? FormWindowState.Maximized : FormWindowState.Normal;
        ApplyRoundedWindow();
    }

    private void ShowAbout() => MessageBox.Show(
        "星轨浏览器\n\n基于 C# + WinForms + WebView2 的极简浏览器。\n每个标签页独立 WebView2，支持油猴脚本与搜索引擎切换。",
        "关于", MessageBoxButtons.OK, MessageBoxIcon.Information);

    // ---------- 设置 ----------
    private AppSettings LoadSettings()
    {
        try
        {
            if (File.Exists(_settingsPath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_settingsPath)) ?? new AppSettings();
        }
        catch { }
        return new AppSettings();
    }

    private void SaveSettings()
    {
        try
        {
            _settings.SearchEngine = EngineKeyFromText(_engineBox.Text);
            File.WriteAllText(_settingsPath, JsonSerializer.Serialize(_settings, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }

    private void ApplySettingsToUi()
    {
        var text = EngineTextFromKey(_settings.SearchEngine);
        if (!_engineBox.Items.Contains(text) && _engineBox.Items.Count > 0) text = (string)_engineBox.Items[0]!;
        _engineBox.SelectedItem = text;
    }

    private static string EngineTextFromKey(string key) => key.ToLowerInvariant() switch
    {
        "bing" => "Bing", "google" => "Google", "duckduckgo" => "DuckDuckGo",
        "baidu" => "百度", "sogou" => "搜狗", "yandex" => "Yandex", _ => "Bing",
    };

    private static string EngineKeyFromText(string text) => text switch
    {
        "Google" => "google", "DuckDuckGo" => "duckduckgo", "百度" => "baidu",
        "搜狗" => "sogou", "Yandex" => "yandex", _ => "bing",
    };

    private void EnsureExampleScript()
    {
        var path = Path.Combine(_scriptsDir, "示例-高亮链接.user.js");
        if (File.Exists(path)) return;
        File.WriteAllText(path, """
            // ==UserScript==
            // @name         示例-高亮链接
            // @namespace    mini-webview2
            // @version      1.0
            // @description  给页面所有链接加淡黄色背景，演示油猴脚本已生效。
            // @match        *://*/*
            // @run-at       document-end
            // ==/UserScript==
            GM_addStyle('a{background:rgba(255,235,120,.28)!important}');
            GM_log('示例油猴脚本已加载：' + location.href);
            """, System.Text.Encoding.UTF8);
    }

    // ---------- WebView 环境 ----------
    private async Task InitializeEnvAsync()
    {
        var options = new CoreWebView2EnvironmentOptions
        {
            AdditionalBrowserArguments =
                "--disable-extensions --disable-background-networking --disable-sync --disable-default-apps " +
                "--no-first-run --disable-features=Translate,MediaRouter,OptimizationHints,InterestFeedContentSuggestions",
        };
        try
        {
            _env = await CoreWebView2Environment.CreateAsync(
                browserExecutableFolder: null,
                userDataFolder: Path.Combine(_dataDir, "webview-data"),
                options: options);
        }
        catch (Exception ex)
        {
            SetStatus("WebView2 初始化失败: " + ex.Message);
            return;
        }

        // 先构建脚本注入内容，再为每个已存在的标签创建视图
        RefreshScriptDefinition();
        foreach (var tab in _tabs.Values.ToList())
            _ = CreateViewAsync(tab, tab.Url);
    }

    private async Task CreateViewAsync(BrowserTab tab, string url)
    {
        if (_env == null) return;
        if (_closing || !_tabs.ContainsKey(tab.Id)) return;
        var view = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = UiTheme.WindowBg };
        _views[tab.Id] = view;

        // 事件（按 view 捕获）
        view.CoreWebView2InitializationCompleted += (_, e) =>
        {
            if (!e.IsSuccess) { SetStatus("WebView 初始化失败: " + e.InitializationException?.Message); return; }
            var core = view.CoreWebView2;
            core.SourceChanged += (_, _) => OnSourceChanged(tab, view);
            core.DocumentTitleChanged += (_, _) => OnTitleChanged(tab, view);
            core.NewWindowRequested += (_, a) => { a.Handled = true; NewTab(a.Uri); };
            core.NavigationCompleted += (_, a) => { if (ReferenceEquals(_activeTabId, tab.Id)) SetStatus(a.IsSuccess ? "就绪" : "导航失败或已取消"); };
        };

        try
        {
            await view.EnsureCoreWebView2Async(_env);
            if (_closing || !_views.ContainsKey(tab.Id)) { view.Dispose(); return; }
            if (!string.IsNullOrEmpty(_scriptJs)) await AttachScriptsAsync(tab.Id, view);

            if (ReferenceEquals(_activeTabId, tab.Id))
                ShowView(tab.Id);
            if (!string.IsNullOrEmpty(url) && url != "about:blank")
                view.CoreWebView2.Navigate(url);
        }
        catch (Exception ex)
        {
            SetStatus("WebView 创建失败: " + ex.Message);
        }
    }

    /// <summary>为每个 CoreWebView2 单独注册脚本，token 各自保存。</summary>
    private async Task AttachScriptsAsync(string tabId, WebView2 view)
    {
        if (view.CoreWebView2 == null || string.IsNullOrEmpty(_scriptJs)) return;
        try
        {
            if (_viewScriptTokens.TryGetValue(tabId, out var old))
                try { view.CoreWebView2.RemoveScriptToExecuteOnDocumentCreated(old); } catch { }
            var token = await view.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(_scriptJs);
            _viewScriptTokens[tabId] = token;
        }
        catch { }
    }

    private void RefreshScriptDefinition()
    {
        _scriptEngine.Scan();
        _scriptJs = _scriptEngine.BuildGlobalInjection();
    }

    private void OnSourceChanged(BrowserTab tab, WebView2 view)
    {
        var url = view.CoreWebView2.Source;
        tab.SetUrl(url);
        if (ReferenceEquals(_activeTabId, tab.Id)) SetAddress(url);
    }

    private void OnTitleChanged(BrowserTab tab, WebView2 view)
    {
        var title = view.CoreWebView2.DocumentTitle;
        tab.SetTitle(title);
        var btn = _tabFlow.Controls.OfType<TabButton>().FirstOrDefault(b => b.TabId == tab.Id);
        if (btn != null) SetTitleSafe(btn, tab.Title);
    }

    private void SetTitleSafe(TabButton btn, string title)
    {
        if (InvokeRequired) { BeginInvoke(() => btn.Title = title); return; }
        btn.Title = title;
    }

    private void SetAddress(string url)
    {
        if (InvokeRequired) { BeginInvoke(() => { if (!_closing) _addressBox.Text = url; }); return; }
        if (!_closing) _addressBox.Text = url;
    }

    private void SetStatus(string text)
    {
        if (InvokeRequired) { BeginInvoke(() => { if (!_closing) _status.Text = text; }); return; }
        if (!_closing) _status.Text = text;
    }

    // ---------- 标签管理 ----------
    private void ShowView(string tabId)
    {
        _content.SuspendLayout();
        foreach (var kv in _views)
        {
            var v = kv.Value;
            if (kv.Key == tabId)
            {
                if (!_content.Controls.Contains(v)) _content.Controls.Add(v);
                v.Visible = true;
                v.BringToFront();
            }
            else v.Visible = false;
        }
        _content.ResumeLayout();
    }

    private void NewTab(string? url = null)
    {
        var tab = new BrowserTab();
        _tabs[tab.Id] = tab;
        if (!string.IsNullOrEmpty(url)) tab.SetUrl(url);

        var btn = new TabButton(tab.Id, tab.Title) { Font = new Font("Microsoft YaHei UI", 9F) };
        btn.Selected += b => ActivateTab(b.TabId);
        btn.CloseRequested += b => CloseTab(b.TabId);
        _tabFlow.Controls.Add(btn);

        ActivateTab(tab.Id);
        _addressBox.Text = url ?? "about:blank";
        if (_env != null) _ = CreateViewAsync(tab, url ?? "about:blank");
    }

    private void ActivateTab(string tabId)
    {
        if (!_tabs.ContainsKey(tabId)) return;
        _activeTabId = tabId;
        foreach (var b in _tabFlow.Controls.OfType<TabButton>()) b.IsActive = b.TabId == tabId;
        if (_views.TryGetValue(tabId, out var view) && view.CoreWebView2 != null)
            SetAddress(view.CoreWebView2.Source);
        else
            SetAddress(_tabs[tabId].Url);
        ShowView(tabId);
    }

    private void CloseTab(string tabId)
    {
        if (!_tabs.ContainsKey(tabId)) return;
        var btn = _tabFlow.Controls.OfType<TabButton>().FirstOrDefault(b => b.TabId == tabId);
        if (btn != null) _tabFlow.Controls.Remove(btn);
        btn?.Dispose();

        if (_views.TryGetValue(tabId, out var view))
        {
            _content.Controls.Remove(view);
            view.Dispose();
            _views.Remove(tabId);
        }
        if (_viewScriptTokens.Remove(tabId, out _)) { }
        _tabs.Remove(tabId);

        if (_tabs.Count == 0) { Close(); return; }
        if (ReferenceEquals(_activeTabId, tabId))
        {
            var next = _tabs.Keys.Last();
            ActivateTab(next);
        }
    }

    private void CloseCurrentTab()
    {
        if (_activeTabId != null) CloseTab(_activeTabId);
    }

    private BrowserTab? CurrentTab() => _activeTabId != null && _tabs.TryGetValue(_activeTabId, out var t) ? t : null;

    // ---------- 导航 ----------
    private void NavigateFromAddress(string? input = null)
    {
        var text = input ?? _addressBox.Text;
        var url = SearchEngines.ResolveUrl(text, EngineKeyFromText(_engineBox.Text));
        var tab = CurrentTab();
        if (tab == null) return;
        tab.SetUrl(url);
        var view = CurrentView();
        if (view?.CoreWebView2 != null) view.CoreWebView2.Navigate(url);
        else _ = CreateViewAsync(tab, url);
        SetAddress(url);
    }

    private WebView2? CurrentView() => _activeTabId != null && _views.TryGetValue(_activeTabId, out var v) ? v : null;

    private void GoBack() { var c = CurrentView()?.CoreWebView2; if (c != null && c.CanGoBack) c.GoBack(); }
    private void GoForward() { var c = CurrentView()?.CoreWebView2; if (c != null && c.CanGoForward) c.GoForward(); }
    private void Reload() => CurrentView()?.CoreWebView2?.Reload();

    // ---------- 脚本 ----------
    private async Task RegisterScriptsAllViewsAsync()
    {
        RefreshScriptDefinition();
        foreach (var (id, view) in _views.ToList())
            await AttachScriptsAsync(id, view);
    }

    private void RefreshScripts(bool reload)
    {
        _ = RegisterScriptsAllViewsAsync().ContinueWith(_ =>
        {
            if (reload) BeginInvoke(() => { foreach (var v in _views.Values) if (v.CoreWebView2 != null) v.CoreWebView2.Reload(); });
        });
    }

    private void OpenScriptManager()
    {
        using var form = new ScriptManagerForm(_scriptsDir);
        if (form.ShowDialog(this) == DialogResult.OK) RefreshScripts(true);
    }

    private static void OpenFolder(string path)
    {
        try { System.Diagnostics.Process.Start("explorer.exe", path); } catch { }
    }

    // ---------- 快捷键 / 关闭 ----------
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.T)) { NewTab(); return true; }
        if (keyData == (Keys.Control | Keys.W)) { CloseCurrentTab(); return true; }
        if (keyData == (Keys.Control | Keys.L)) { _addressBox.Focus(); _addressBox.SelectAll(); return true; }
        if (keyData == (Keys.Control | Keys.R) || keyData == Keys.F5) { Reload(); return true; }
        if (keyData == (Keys.Control | Keys.E)) { NavigateFromAddress(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _closing = true;
        SaveSettings();
        foreach (var v in _views.Values)
            try { v.Dispose(); } catch { }
        base.OnFormClosing(e);
    }
}
