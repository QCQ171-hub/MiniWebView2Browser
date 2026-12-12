using System.Diagnostics;

namespace MiniWebView2Browser;

public sealed class ScriptManagerForm : Form
{
    private readonly string _scriptsDir;
    private readonly ListBox _list = new() { Dock = DockStyle.Left, Width = 240 };
    private readonly TextBox _editor = new() { Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Both,
        Font = new Font("Consolas", 10F), AcceptsReturn = true, AcceptsTab = true, WordWrap = false };

    public ScriptManagerForm(string scriptsDir)
    {
        _scriptsDir = scriptsDir;
        Text = "油猴脚本管理器";
        Size = new Size(1000, 680);
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Microsoft YaHei UI", 9F);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(8) };
        buttons.Controls.Add(MakeButton("新建脚本", OnNew));
        buttons.Controls.Add(MakeButton("保存", OnSave));
        buttons.Controls.Add(MakeButton("删除", OnDelete));
        buttons.Controls.Add(MakeButton("打开目录", () => { try { Process.Start("explorer.exe", _scriptsDir); } catch { } }));
        buttons.Controls.Add(MakeButton("确定", () => { OnSave(); DialogResult = DialogResult.OK; Close(); }));

        var split = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 240, Orientation = Orientation.Vertical };
        split.Panel1.Controls.Add(_list);
        split.Panel2.Controls.Add(_editor);
        Controls.Add(split);
        Controls.Add(buttons);

        _list.SelectedIndexChanged += (_, _) => LoadSelected();
        RefreshList();
    }

    private static Button MakeButton(string text, Action onClick)
    {
        var b = new Button { Text = text, AutoSize = true, Padding = new Padding(6, 3, 6, 3), Margin = new Padding(0, 0, 8, 0) };
        b.Click += (_, _) => onClick();
        return b;
    }

    private IEnumerable<string> ScriptFiles() => Directory.EnumerateFiles(_scriptsDir, "*.user.js", SearchOption.AllDirectories)
        .OrderBy(f => f, StringComparer.OrdinalIgnoreCase);

    private void RefreshList()
    {
        var files = ScriptFiles().ToList();
        _list.Items.Clear();
        foreach (var f in files)
            _list.Items.Add(new ScriptItem(Path.GetFileName(f), f));
        if (_list.Items.Count > 0) _list.SelectedIndex = 0;
        else _editor.Clear();
    }

    private void LoadSelected()
    {
        if (_list.SelectedItem is not ScriptItem item) { _editor.Clear(); return; }
        try { _editor.Text = File.ReadAllText(item.FullPath, System.Text.Encoding.UTF8); }
        catch (Exception ex) { MessageBox.Show(ex.Message); }
    }

    private void OnNew()
    {
        var name = "新脚本-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".user.js";
        var path = Path.Combine(_scriptsDir, name);
        var code = """
            // ==UserScript==
            // @name         新脚本
            // @namespace    mini-webview2
            // @version      1.0
            // @description  在这里描述脚本。
            // @match        *://*/*
            // @run-at       document-end
            // ==/UserScript==

            GM_log('hello from userscript');
            """;
        File.WriteAllText(path, code, System.Text.Encoding.UTF8);
        RefreshList();
    }

    private void OnSave()
    {
        if (_list.SelectedItem is not ScriptItem item) return;
        try { File.WriteAllText(item.FullPath, _editor.Text, System.Text.Encoding.UTF8); }
        catch (Exception ex) { MessageBox.Show(ex.Message); }
    }

    private void OnDelete()
    {
        if (_list.SelectedItem is not ScriptItem item) return;
        if (MessageBox.Show($"删除 {item.Name}？", "确认", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        try { File.Delete(item.FullPath); RefreshList(); }
        catch (Exception ex) { MessageBox.Show(ex.Message); }
    }

    private sealed record ScriptItem(string Name, string FullPath)
    {
        public override string ToString() => Name;
    }
}
