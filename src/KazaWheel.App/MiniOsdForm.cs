using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using KazaWheel.App.Native;

namespace KazaWheel.App;

/// <summary>
/// Translucent, click-through, non-activating mini OSD toast displayed at bottom-right above the
/// taskbar when volume/mute or Always-on-Top state changes. Never steals focus or blocks clicks.
/// </summary>
internal sealed class MiniOsdForm : Form
{
    private const int BaseWidth = 236;
    private const int BaseHeight = 64;
    private const int BaseCornerRadius = 12;
    private const int DisplayDurationMs = 1200;

    private readonly System.Windows.Forms.Timer _hideTimer;

    private OsdMode _mode = OsdMode.Volume;
    private int _volumePercent;
    private bool _isMuted;
    private string _title = string.Empty;
    private string _subtitle = string.Empty;
    private bool _accentActive = true;

    private enum OsdMode
    {
        Volume,
        Status,
    }

    public MiniOsdForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        Opacity = 0.93;
        BackColor = Color.FromArgb(24, 24, 30);

        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.UserPaint,
            true);

        _hideTimer = new System.Windows.Forms.Timer { Interval = DisplayDurationMs };
        _hideTimer.Tick += (_, _) =>
        {
            _hideTimer.Stop();
            Hide();
        };

        ApplyScaledSizeAndRegion();
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= (int)(
                Win32Native.WS_EX_NOACTIVATE |
                Win32Native.WS_EX_TOOLWINDOW |
                Win32Native.WS_EX_TOPMOST |
                Win32Native.WS_EX_TRANSPARENT);
            return cp;
        }
    }

    public void ShowVolume(int percent, bool isMuted)
    {
        _mode = OsdMode.Volume;
        _volumePercent = Math.Clamp(percent, 0, 100);
        _isMuted = isMuted;
        _title = isMuted ? $"ミュート ({_volumePercent}%)" : $"音量 {_volumePercent}%";
        _subtitle = string.Empty;
        _accentActive = !isMuted && _volumePercent > 0;

        PresentWithoutActivation();
    }

    public void ShowTopMost(bool isTopMost, string windowTitle)
    {
        _mode = OsdMode.Status;
        _title = isTopMost ? "最前面表示: ON" : "最前面表示: OFF";
        _subtitle = string.IsNullOrWhiteSpace(windowTitle) ? "ウィンドウ" : windowTitle.Trim();
        _accentActive = isTopMost;

        PresentWithoutActivation();
    }

    private void PresentWithoutActivation()
    {
        ApplyScaledSizeAndRegion();
        var area = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1040);
        var margin = Scale(16);
        var x = area.Right - Width - margin;
        var y = area.Bottom - Height - margin;

        // Ensure handle exists, then place and show without ever activating or taking focus.
        _ = Handle;
        Win32Native.SetWindowPos(
            Handle,
            Win32Native.HWND_TOPMOST,
            x,
            y,
            Width,
            Height,
            Win32Native.SWP_NOACTIVATE);

        if (!Visible)
        {
            Win32Native.ShowWindow(Handle, Win32Native.SW_SHOWNOACTIVATE);
        }

        Invalidate();
        _hideTimer.Stop();
        _hideTimer.Start();
    }

    private void ApplyScaledSizeAndRegion()
    {
        var w = Scale(BaseWidth);
        var h = Scale(BaseHeight);
        if (Width != w || Height != h || Region is null)
        {
            Size = new Size(w, h);
            using var path = CreateRoundedRectPath(new Rectangle(0, 0, w, h), Scale(BaseCornerRadius));
            var oldRegion = Region;
            Region = new Region(path);
            oldRegion?.Dispose();
        }
    }

    private int Scale(int px) => Math.Max(1, (int)Math.Round(px * (DeviceDpi / 96f)));

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
        var radius = Scale(BaseCornerRadius);

        using var bgBrush = new SolidBrush(Color.FromArgb(26, 28, 34));
        using var borderPen = new Pen(Color.FromArgb(68, 76, 92), 1f);
        using var panelPath = CreateRoundedRectPath(bounds, radius);
        g.FillPath(bgBrush, panelPath);
        g.DrawPath(borderPen, panelPath);

        var accent = _accentActive
            ? Color.FromArgb(56, 189, 248) // Sky blue matching KazaWheel icon
            : Color.FromArgb(148, 163, 184); // Muted slate

        var padX = Scale(14);
        var padY = Scale(11);

        if (_mode == OsdMode.Volume)
        {
            DrawVolumeContent(g, padX, padY, accent);
        }
        else
        {
            DrawStatusContent(g, padX, padY, accent);
        }
    }

    private void DrawVolumeContent(Graphics g, int padX, int padY, Color accent)
    {
        using var titleFont = new Font("Yu Gothic UI", 10.5f, FontStyle.Bold);
        using var textBrush = new SolidBrush(Color.FromArgb(241, 245, 249));
        using var mutedBrush = new SolidBrush(Color.FromArgb(148, 163, 184));

        // Left status dot / speaker badge
        var dotSize = Scale(10);
        var dotY = padY + Scale(5);
        using (var dotBrush = new SolidBrush(accent))
        {
            g.FillEllipse(dotBrush, padX, dotY, dotSize, dotSize);
        }

        var textX = padX + dotSize + Scale(8);
        g.DrawString(_title, titleFont, _isMuted ? mutedBrush : textBrush, textX, padY);

        // Progress bar track
        var barY = Height - Scale(18);
        var barHeight = Scale(7);
        var barWidth = Width - (padX * 2);
        var barRadius = Math.Max(2, barHeight / 2);

        using var trackPath = CreateRoundedRectPath(new Rectangle(padX, barY, barWidth, barHeight), barRadius);
        using var trackBrush = new SolidBrush(Color.FromArgb(52, 58, 70));
        g.FillPath(trackBrush, trackPath);

        var fillWidth = (int)Math.Round(barWidth * (_volumePercent / 100.0));
        if (fillWidth > 0)
        {
            fillWidth = Math.Max(barHeight, Math.Min(barWidth, fillWidth));
            using var fillPath = CreateRoundedRectPath(new Rectangle(padX, barY, fillWidth, barHeight), barRadius);
            using var fillBrush = new SolidBrush(accent);
            g.FillPath(fillBrush, fillPath);
        }
    }

    private void DrawStatusContent(Graphics g, int padX, int padY, Color accent)
    {
        using var titleFont = new Font("Yu Gothic UI", 10.0f, FontStyle.Bold);
        using var subFont = new Font("Yu Gothic UI", 8.5f, FontStyle.Regular);
        using var textBrush = new SolidBrush(Color.FromArgb(241, 245, 249));
        using var subBrush = new SolidBrush(Color.FromArgb(165, 177, 194));

        // Left accent pill
        var pillW = Scale(4);
        var pillH = Height - (padY * 2);
        using (var pillPath = CreateRoundedRectPath(new Rectangle(padX, padY, pillW, pillH), Scale(2)))
        using (var pillBrush = new SolidBrush(accent))
        {
            g.FillPath(pillBrush, pillPath);
        }

        var textX = padX + pillW + Scale(10);
        var textWidth = Width - textX - padX;
        using var format = new StringFormat
        {
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.NoWrap,
        };

        g.DrawString(_title, titleFont, textBrush, new RectangleF(textX, padY, textWidth, Scale(22)), format);
        g.DrawString(_subtitle, subFont, subBrush, new RectangleF(textX, padY + Scale(23), textWidth, Scale(18)), format);
    }

    private static GraphicsPath CreateRoundedRectPath(Rectangle rect, int radius)
    {
        var path = new GraphicsPath();
        var diameter = Math.Max(2, Math.Min(radius * 2, Math.Min(rect.Width, rect.Height)));
        var arc = new Rectangle(rect.Location, new Size(diameter, diameter));

        path.AddArc(arc, 180, 90);
        arc.X = rect.Right - diameter;
        path.AddArc(arc, 270, 90);
        arc.Y = rect.Bottom - diameter;
        path.AddArc(arc, 0, 90);
        arc.X = rect.Left;
        path.AddArc(arc, 90, 90);
        path.CloseFigure();
        return path;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _hideTimer.Dispose();
        }

        base.Dispose(disposing);
    }
}
