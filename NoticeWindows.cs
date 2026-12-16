using System;
using System.Drawing;
using System.Windows.Forms;

namespace BlinkReminder;

/// <summary>A borderless window on one monitor that takes neither focus nor mouse input.</summary>
internal abstract class NoticeWindow : Form
{
    protected Screen TargetScreen { get; }

    protected NoticeWindow(Screen screen)
    {
        TargetScreen = screen;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        AutoScaleMode = AutoScaleMode.None;
        // The layered window and WS_EX_TRANSPARENT together pass mouse input through.
        Opacity = 0.96;
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            const int WS_EX_TOOLWINDOW = 0x00000080;
            const int WS_EX_NOACTIVATE = 0x08000000;
            const int WS_EX_TRANSPARENT = 0x00000020;
            var parameters = base.CreateParams;
            parameters.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TRANSPARENT;
            return parameters;
        }
    }

    protected Rectangle GetWorkingArea()
    {
        Rectangle area = TargetScreen.WorkingArea;
        if (!IsHandleCreated)
        {
            // Create the hidden window on its destination screen to obtain that screen's DPI.
            Bounds = new Rectangle(area.Left + area.Width / 2, area.Top + area.Height / 2, 1, 1);
            _ = Handle;
        }
        return area;
    }

    protected int ScalePixels(int pixels) => LogicalToDeviceUnits(pixels);
}

/// <summary>The colored line, band or frame along the edges of the working area.</summary>
internal sealed class EdgeForm(Screen screen) : NoticeWindow(screen)
{
    private AlertLevel _level;

    public void ShowEdge(AlertLevel level, Color color, double opacity)
    {
        Opacity = opacity;
        if (Visible && _level == level)
            return;

        _level = level;
        BackColor = color;
        Rectangle area = GetWorkingArea();
        (int lineWidth, int sideHeight) = level switch
        {
            AlertLevel.Faint => (ScalePixels(3), 0),
            AlertLevel.Strong => (ScalePixels(10), area.Height),
            _ => (ScalePixels(7), ScalePixels(160))
        };
        int height = Math.Min(area.Height, Math.Max(lineWidth, sideHeight));
        int thickness = Math.Min(height, Math.Min(area.Width, lineWidth));
        var outline = new Region(new Rectangle(0, height - thickness, area.Width, thickness));
        if (sideHeight > 0)
        {
            outline.Union(new Rectangle(0, 0, thickness, height));
            outline.Union(new Rectangle(area.Width - thickness, 0, thickness, height));
        }
        if (level == AlertLevel.Strong)
            outline.Union(new Rectangle(0, 0, area.Width, thickness));
        Region = outline;
        Bounds = new Rectangle(area.Left, area.Bottom - height, area.Width, height);
        if (!Visible)
            Show();
    }
}

/// <summary>The text label centered at the bottom of the working area.</summary>
internal sealed class BlinkForm : NoticeWindow
{
    private const TextFormatFlags TextFlags = TextFormatFlags.HorizontalCenter
        | TextFormatFlags.VerticalCenter
        | TextFormatFlags.SingleLine
        | TextFormatFlags.NoPrefix;

    private Font? _noticeFont;
    private bool _isLarge;

    public BlinkForm(Screen screen) : base(screen)
    {
        BackColor = Color.FromArgb(25, 25, 25);
        DoubleBuffered = true;
    }

    public void ShowNotice(string text, Color color, bool isBreak, bool isLarge)
    {
        Rectangle area = GetWorkingArea();
        if (_noticeFont is null || _isLarge != isLarge)
        {
            _noticeFont?.Dispose();
            // The size is in device pixels because this window paints its own text and is
            // recreated whenever the display settings change.
            _noticeFont = new Font(
                SystemFonts.MessageBoxFont?.FontFamily ?? FontFamily.GenericSansSerif,
                ScalePixels(isLarge ? 44 : 27),
                FontStyle.Bold,
                GraphicsUnit.Pixel);
            _isLarge = isLarge;
        }

        ForeColor = color;
        UpdateNotice(text);

        Size textSize = TextRenderer.MeasureText(text, _noticeFont);
        int width = Math.Min(area.Width,
            Math.Max(ScalePixels(isBreak ? 420 : 152), textSize.Width + ScalePixels(isLarge ? 72 : 40)));
        int height = Math.Min(area.Height, textSize.Height + ScalePixels(isLarge ? 44 : isBreak ? 40 : 10));
        // The large label also has to clear the thicker frame below it.
        int margin = Math.Min(area.Height - height, ScalePixels(isLarge ? 24 : 8));
        Bounds = new Rectangle(area.Left + (area.Width - width) / 2,
            area.Bottom - height - margin, width, height);
        Invalidate();
        if (!Visible)
            Show();
    }

    public void UpdateNotice(string text) => Text = text;

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        TextRenderer.DrawText(e.Graphics, Text, _noticeFont, ClientRectangle, ForeColor, TextFlags);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _noticeFont?.Dispose();
            _noticeFont = null;
        }
    }
}
