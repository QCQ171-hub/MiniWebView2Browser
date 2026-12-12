using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace MiniWebView2Browser;

internal static class UiTheme
{
    // Chrome 深色配色
    public static readonly Color WindowBg = Color.FromArgb(28, 29, 32);
    public static readonly Color TitleBg = Color.FromArgb(32, 33, 37);
    public static readonly Color TabBarBg = Color.FromArgb(24, 25, 28);
    public static readonly Color TabActive = Color.FromArgb(45, 47, 52);
    public static readonly Color TabInactive = Color.FromArgb(34, 35, 39);
    public static readonly Color ToolbarBg = Color.FromArgb(38, 40, 44);
    public static readonly Color Surface = Color.FromArgb(48, 50, 55);
    public static readonly Color SurfaceHover = Color.FromArgb(62, 65, 71);
    public static readonly Color Accent = Color.FromArgb(96, 165, 250);
    public static readonly Color AccentHover = Color.FromArgb(66, 133, 244);
    public static readonly Color Text = Color.FromArgb(236, 237, 240);
    public static readonly Color Muted = Color.FromArgb(154, 157, 165);
    public static readonly Color Border = Color.FromArgb(70, 72, 78);
    public static readonly Color Danger = Color.FromArgb(224, 96, 96);

    public static Region RoundedRegion(int w, int h, int radius)
    {
        var path = new GraphicsPath();
        if (w <= 0 || h <= 0) return new Region();
        radius = Math.Max(1, Math.Min(radius, Math.Min(w, h) / 2));
        path.AddArc(0, 0, radius, radius, 180, 90);
        path.AddArc(w - radius, 0, radius, radius, 270, 90);
        path.AddArc(w - radius, h - radius, radius, radius, 0, 90);
        path.AddArc(0, h - radius, radius, radius, 90, 90);
        path.CloseFigure();
        return new Region(path);
    }

    public static void ApplyRounded(Control c, int radius)
    {
        if (c.Width <= 0 || c.Height <= 0) return;
        c.Region?.Dispose();
        c.Region = RoundedRegion(c.Width, c.Height, radius);
    }

    public static GraphicsPath TabPath(int w, int h, int radius)
    {
        var p = new GraphicsPath();
        radius = Math.Max(1, Math.Min(radius, w / 2));
        p.StartFigure();
        p.AddArc(0, 0, radius, radius, 180, 90);
        p.AddLine(radius, 0, w - radius, 0);
        p.AddArc(w - radius, 0, radius, radius, 270, 90);
        p.AddLine(w, radius, w, h);
        p.AddLine(w, h, 0, h);
        p.CloseFigure();
        return p;
    }
}

/// <summary>圆角面板，用作地址栏宿主等，内容自动裁剪成圆角。</summary>
internal sealed class RoundPanel : Panel
{
    [Browsable(false)] [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Radius { get; set; } = 12;
    [Browsable(false)] [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color FillColor { get; set; } = UiTheme.Surface;
    [Browsable(false)] [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BorderColor { get; set; } = UiTheme.Border;
    [Browsable(false)] [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool DrawBorder { get; set; } = true;

    public RoundPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        UiTheme.ApplyRounded(this, Radius);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var brush = new SolidBrush(FillColor);
        e.Graphics.FillRectangle(brush, ClientRectangle);
        if (DrawBorder && Width > 1 && Height > 1)
        {
            using var pen = new Pen(BorderColor);
            using var path = new GraphicsPath();
            int r = Math.Min(Radius, Math.Min(Width, Height) / 2);
            path.AddArc(0.5f, 0.5f, r, r, 180, 90);
            path.AddArc(Width - r - 0.5f, 0.5f, r, r, 270, 90);
            path.AddArc(Width - r - 0.5f, Height - r - 0.5f, r, r, 0, 90);
            path.AddArc(0.5f, Height - r - 0.5f, r, r, 90, 90);
            path.CloseFigure();
            e.Graphics.DrawPath(pen, path);
        }
    }
}

/// <summary>扁平圆形/圆角图标按钮，用于导航与标题栏。</summary>
internal sealed class FlatIconButton : Button
{
    private bool _hover;

    public FlatIconButton(string text, int size = 34, bool circle = true)
    {
        Text = text;
        Width = size;
        Height = size;
        FlatStyle = FlatStyle.Flat;
        Font = new Font("Segoe UI Symbol", 11F, FontStyle.Regular);
        ForeColor = UiTheme.Text;
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
        Margin = Padding.Empty;
        Padding = Padding.Empty;
        FlatAppearance.BorderSize = 0;
        FlatAppearance.MouseDownBackColor = Color.Transparent;
        FlatAppearance.MouseOverBackColor = Color.Transparent;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        UiTheme.ApplyRounded(this, circle ? size / 2 : 8);
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var brush = new SolidBrush(_hover ? UiTheme.SurfaceHover : Color.Transparent);
        e.Graphics.FillRectangle(brush, ClientRectangle);
        using var textBrush = new SolidBrush(Enabled ? ForeColor : UiTheme.Muted);
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        e.Graphics.DrawString(Text, Font, textBrush, ClientRectangle, sf);
    }
}

/// <summary>浏览器标签按钮：显示标题、右上角关闭按钮，支持选中态与悬停态。</summary>
internal sealed class TabButton : Control
{
    public string TabId { get; }
    public event Action<TabButton>? CloseRequested;
    public event Action<TabButton>? Selected;

    private bool _active;
    private bool _hover;
    private bool _closeHover;
    private string _title = "新标签页";

    public TabButton(string id, string title)
    {
        TabId = id;
        _title = title;
        Height = 40;
        Width = 190;
        Cursor = Cursors.Hand;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    [Browsable(false)] [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsActive
    {
        get => _active;
        set { if (_active != value) { _active = value; Invalidate(); } }
    }

    [Browsable(false)] [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Title
    {
        get => _title;
        set
        {
            _title = string.IsNullOrWhiteSpace(value) ? "新标签页" : value;
            Invalidate();
        }
    }

    private Rectangle CloseRect => new(Width - 28, (Height - 18) / 2, 18, 18);

    protected override void OnMouseMove(MouseEventArgs e)
    {
        bool ch = CloseRect.Contains(e.Location);
        if (ch != _closeHover) { _closeHover = ch; Invalidate(); }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = false;
        _closeHover = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            if (CloseRect.Contains(e.Location)) CloseRequested?.Invoke(this);
            else Selected?.Invoke(this);
        }
        base.OnMouseDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color bg = _active ? UiTheme.TabActive : (_hover ? UiTheme.TabInactive : UiTheme.TabBarBg);
        using (var path = UiTheme.TabPath(Width, Height, 10))
        using (var brush = new SolidBrush(bg))
            g.FillPath(brush, path);

        // 底部分隔线
        using (var pen = new Pen(_active ? UiTheme.TabActive : UiTheme.Border))
            g.DrawLine(pen, 0, Height - 1, Width, Height - 1);

        // 标题（留出关闭按钮空间）
        int textWidth = Width - 44;
        using var tb = new SolidBrush(_active ? UiTheme.Text : UiTheme.Muted);
        var sf = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
        g.DrawString(_title, Font, tb, new Rectangle(12, 0, textWidth, Height - 2), sf);

        // 关闭按钮
        var r = CloseRect;
        if (_active || _hover || _closeHover)
        {
            using var cb = new SolidBrush(_closeHover ? UiTheme.Danger : Color.FromArgb(120, 154, 157, 165));
            g.FillEllipse(cb, r);
            using var xp = new Pen(UiTheme.TabActive, 1.6f);
            g.DrawLine(xp, r.Left + 5, r.Top + 5, r.Right - 5, r.Bottom - 5);
            g.DrawLine(xp, r.Right - 5, r.Top + 5, r.Left + 5, r.Bottom - 5);
        }
    }
}
