using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using UiTimer = System.Windows.Forms.Timer;

namespace BlinkReminder;

internal static class Program
{
    private const string MutexName = @"Local\BlinkReminder.SingleInstance";

    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(false, MutexName, out bool isFirstInstance);
        if (!isFirstInstance)
            return;

        ApplicationConfiguration.Initialize();
        using var context = new BlinkReminderContext();
        Application.Run(context);
        GC.KeepAlive(mutex);
    }
}

internal sealed class BlinkReminderContext : ApplicationContext
{
    private static readonly TimeSpan ReminderInterval = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan ReminderDuration = TimeSpan.FromSeconds(6);
    private static readonly TimeSpan BreakInterval = TimeSpan.FromMinutes(20);
    private static readonly TimeSpan SilenceDuration = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan PulseDuration = TimeSpan.FromSeconds(2.6);
    private const int BreakDurationSeconds = 20;
    private const string BlinkText = "PISQUE";

    private readonly UiTimer _reminderTimer = new() { Interval = (int)ReminderInterval.TotalMilliseconds };
    private readonly UiTimer _hideTimer = new() { Interval = (int)ReminderDuration.TotalMilliseconds };
    private readonly UiTimer _breakTimer = new() { Interval = (int)BreakInterval.TotalMilliseconds };
    private readonly UiTimer _countdownTimer = new() { Interval = 200 };
    private readonly UiTimer _pulseTimer = new() { Interval = 25 };
    private readonly UiTimer _silenceTimer = new() { Interval = (int)SilenceDuration.TotalMilliseconds };
    private readonly Stopwatch _breakClock = new();
    private readonly Stopwatch _pulseClock = new();
    private readonly List<(BlinkForm Notice, EdgeForm Edge)> _forms = [];
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripItem _blinkItem;
    private readonly ToolStripItem _breakItem;
    private readonly ToolStripItem _silenceItem;
    private readonly NotifyIcon _trayIcon;
    private readonly Icon? _exeIcon;
    private readonly SynchronizationContext _uiContext;
    private int _lastDisplayedSeconds;
    private bool _disposed;

    public BlinkReminderContext()
    {
        RefreshScreens();

        _reminderTimer.Tick += (_, _) => ShowReminder();
        _hideTimer.Tick += (_, _) =>
        {
            _hideTimer.Stop();
            if (!_breakClock.IsRunning)
                HideAllForms();
        };
        _breakTimer.Tick += (_, _) => StartBreak();
        _countdownTimer.Tick += (_, _) => UpdateCountdown();
        _pulseTimer.Tick += (_, _) => UpdatePulse();
        _silenceTimer.Tick += (_, _) => ResumeReminders();

        _menu = new ContextMenuStrip();
        _blinkItem = _menu.Items.Add("Lembrar de piscar agora", null, (_, _) => ShowReminder());
        _breakItem = _menu.Items.Add("Iniciar 20-20-20 agora", null, (_, _) => StartBreak());
        _menu.Items.Add(new ToolStripSeparator());
        _silenceItem = _menu.Items.Add("Silenciar por 30 minutos", null, (_, _) =>
        {
            if (_silenceTimer.Enabled)
                ResumeReminders();
            else
                SilenceReminders();
        });
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("Sair", null, (_, _) => ExitThread());

        _exeIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        _trayIcon = new NotifyIcon
        {
            Icon = _exeIcon ?? SystemIcons.Information,
            Text = "Blink Reminder",
            ContextMenuStrip = _menu,
            Visible = true
        };

        _uiContext = SynchronizationContext.Current!;
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        _reminderTimer.Start();
        _breakTimer.Start();
    }

    private void ShowReminder()
    {
        if (_breakClock.IsRunning || _silenceTimer.Enabled)
            return;

        _hideTimer.Stop();
        foreach (var (notice, _) in _forms)
            notice.ShowNotice(BlinkText);
        StartPulse();
        _hideTimer.Start();
    }

    private void StartBreak()
    {
        if (_breakClock.IsRunning || _silenceTimer.Enabled)
            return;

        _hideTimer.Stop();
        _lastDisplayedSeconds = BreakDurationSeconds;
        foreach (var (notice, _) in _forms)
            notice.ShowNotice(BreakText(_lastDisplayedSeconds), isBreak: true);

        _breakClock.Restart();
        StartPulse();
        _countdownTimer.Start();
    }

    private void UpdateCountdown()
    {
        int remaining = (int)Math.Ceiling(BreakDurationSeconds - _breakClock.Elapsed.TotalSeconds);
        if (remaining <= 0)
        {
            _countdownTimer.Stop();
            _breakClock.Reset();
            HideAllForms();
            return;
        }

        if (remaining == _lastDisplayedSeconds)
            return;

        _lastDisplayedSeconds = remaining;
        foreach (var (notice, _) in _forms)
            notice.UpdateNotice(BreakText(remaining));
    }

    private static string BreakText(int seconds) => $"OLHE PARA LONGE  •  {seconds} s";

    private void HideAllForms()
    {
        StopPulse();
        foreach (var (notice, _) in _forms)
            notice.Hide();
    }

    private void StartPulse()
    {
        _pulseClock.Restart();
        UpdatePulse();
        _pulseTimer.Start();
    }

    private void UpdatePulse()
    {
        double progress = _pulseClock.Elapsed / PulseDuration;
        if (progress >= 1)
        {
            StopPulse();
            return;
        }

        // Rise quickly, hold the highlight briefly, then fade out.
        double opacity = 0.98 * Math.Min(1, Math.Min(0.30 + progress / 0.14, (1 - progress) / 0.40));
        foreach (var (_, edge) in _forms)
            edge.ShowPulse(opacity);
    }

    private void StopPulse()
    {
        _pulseTimer.Stop();
        _pulseClock.Reset();
        foreach (var (_, edge) in _forms)
            edge.Hide();
    }

    private void SilenceReminders()
    {
        _silenceTimer.Start();
        _reminderTimer.Stop();
        _breakTimer.Stop();
        _hideTimer.Stop();
        if (!_breakClock.IsRunning)
            HideAllForms();

        _blinkItem.Enabled = false;
        _breakItem.Enabled = false;
        _silenceItem.Text = "Retomar lembretes";
        _trayIcon.Text = "Blink Reminder (silenciado)";
    }

    private void ResumeReminders()
    {
        _silenceTimer.Stop();
        _reminderTimer.Start();
        _breakTimer.Start();
        _blinkItem.Enabled = true;
        _breakItem.Enabled = true;
        _silenceItem.Text = "Silenciar por 30 minutos";
        _trayIcon.Text = "Blink Reminder";
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        _uiContext.Post(_ =>
        {
            if (!_disposed)
                RefreshScreens();
        }, null);
    }

    private void RefreshScreens()
    {
        DisposeForms();
        foreach (var screen in Screen.AllScreens)
            _forms.Add((new BlinkForm(screen), new EdgeForm(screen)));

        if (_breakClock.IsRunning)
        {
            int remaining = (int)Math.Ceiling(BreakDurationSeconds - _breakClock.Elapsed.TotalSeconds);
            if (remaining <= 0)
            {
                UpdateCountdown();
                return;
            }

            _lastDisplayedSeconds = remaining;
            foreach (var (notice, _) in _forms)
                notice.ShowNotice(BreakText(remaining), isBreak: true);
        }
        else if (_hideTimer.Enabled)
        {
            foreach (var (notice, _) in _forms)
                notice.ShowNotice(BlinkText);
        }

        if (_pulseTimer.Enabled)
            UpdatePulse();
    }

    private void DisposeForms()
    {
        foreach (var (notice, edge) in _forms)
        {
            notice.Dispose();
            edge.Dispose();
        }
        _forms.Clear();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            _reminderTimer.Dispose();
            _hideTimer.Dispose();
            _breakTimer.Dispose();
            _countdownTimer.Dispose();
            _pulseTimer.Dispose();
            _silenceTimer.Dispose();

            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _menu.Dispose();
            _exeIcon?.Dispose();

            DisposeForms();
        }

        base.Dispose(disposing);
    }
}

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

internal sealed class EdgeForm(Screen screen) : NoticeWindow(screen)
{
    public void ShowPulse(double opacity)
    {
        Opacity = opacity;
        if (Visible)
            return;

        BackColor = Color.FromArgb(105, 206, 255);
        Rectangle area = GetWorkingArea();
        int height = Math.Min(area.Height, ScalePixels(160));
        int thickness = Math.Min(height, Math.Min(area.Width, ScalePixels(7)));
        var outline = new Region(new Rectangle(0, height - thickness, area.Width, thickness));
        outline.Union(new Rectangle(0, 0, thickness, height));
        outline.Union(new Rectangle(area.Width - thickness, 0, thickness, height));
        Region = outline;
        Bounds = new Rectangle(area.Left, area.Bottom - height, area.Width, height);
        Show();
    }
}

internal sealed class BlinkForm : NoticeWindow
{
    private readonly Label _label;
    private readonly Font _noticeFont;
    private bool _fontDisposed;

    public BlinkForm(Screen screen) : base(screen)
    {
        BackColor = Color.FromArgb(25, 25, 25);
        _noticeFont = new Font(
            SystemFonts.MessageBoxFont?.FontFamily ?? FontFamily.GenericSansSerif,
            20,
            FontStyle.Bold);
        _label = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = Color.White,
            Font = _noticeFont
        };
        Controls.Add(_label);
    }

    public void ShowNotice(string text, bool isBreak = false)
    {
        UpdateNotice(text);
        Rectangle area = GetWorkingArea();
        int width = Math.Min(area.Width, ScalePixels(isBreak ? 420 : 152));
        int height = Math.Min(area.Height, ScalePixels(isBreak ? 76 : 46));
        int margin = Math.Min(area.Height - height, ScalePixels(8));
        Bounds = new Rectangle(area.Left + (area.Width - width) / 2,
            area.Bottom - height - margin, width, height);
        if (!Visible)
            Show();
    }

    public void UpdateNotice(string text) => _label.Text = text;

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && !_fontDisposed)
        {
            _fontDisposed = true;
            _noticeFont.Dispose();
        }
    }
}
