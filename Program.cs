using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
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
    private const int BreakDurationSeconds = 20;

    private readonly UiTimer _reminderTimer = new() { Interval = (int)ReminderInterval.TotalMilliseconds };
    private readonly UiTimer _hideTimer = new() { Interval = (int)ReminderDuration.TotalMilliseconds };
    private readonly UiTimer _breakTimer = new() { Interval = (int)BreakInterval.TotalMilliseconds };
    private readonly UiTimer _countdownTimer = new() { Interval = 200 };
    private readonly Stopwatch _breakClock = new();
    private readonly List<BlinkForm> _forms = [];
    private readonly ContextMenuStrip _menu;
    private readonly NotifyIcon _trayIcon;
    private readonly Icon? _exeIcon;
    private int _lastDisplayedSeconds;
    private bool _disposed;

    public BlinkReminderContext()
    {
        foreach (var screen in Screen.AllScreens)
            _forms.Add(new BlinkForm(screen));

        _reminderTimer.Tick += (_, _) => ShowReminder();
        _hideTimer.Tick += (_, _) =>
        {
            _hideTimer.Stop();
            if (!_breakClock.IsRunning)
                HideAllForms();
        };
        _breakTimer.Tick += (_, _) => StartBreak();
        _countdownTimer.Tick += (_, _) => UpdateCountdown();

        _menu = new ContextMenuStrip();
        _menu.Items.Add("Lembrar de piscar agora", null, (_, _) => ShowReminder());
        _menu.Items.Add("Iniciar 20-20-20 agora", null, (_, _) => StartBreak());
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

        _reminderTimer.Start();
        _breakTimer.Start();
    }

    private void ShowReminder()
    {
        if (_breakClock.IsRunning)
            return;

        _hideTimer.Stop();
        foreach (var form in _forms)
            form.ShowNotice("● PISQUE");
        _hideTimer.Start();
    }

    private void StartBreak()
    {
        if (_breakClock.IsRunning)
            return;

        _hideTimer.Stop();
        _lastDisplayedSeconds = BreakDurationSeconds;
        foreach (var form in _forms)
            form.ShowNotice(BreakText(_lastDisplayedSeconds), isBreak: true);

        _breakClock.Restart();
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
        foreach (var form in _forms)
            form.UpdateNotice(BreakText(remaining));
    }

    private static string BreakText(int seconds) => $"OLHE PARA LONGE  •  {seconds} s";

    private void HideAllForms()
    {
        foreach (var form in _forms)
            form.Hide();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            _reminderTimer.Dispose();
            _hideTimer.Dispose();
            _breakTimer.Dispose();
            _countdownTimer.Dispose();

            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _menu.Dispose();
            _exeIcon?.Dispose();

            foreach (var form in _forms)
                form.Dispose();
            _forms.Clear();
        }

        base.Dispose(disposing);
    }
}

internal sealed class BlinkForm : Form
{
    private const int BottomMargin = 36;
    private static readonly Size BlinkNoticeSize = new(360, 80);
    private static readonly Size BreakNoticeSize = new(420, 100);
    private readonly Screen _screen;
    private readonly Label _label;
    private readonly Font _noticeFont;
    private bool _fontDisposed;

    public BlinkForm(Screen screen)
    {
        _screen = screen;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        Opacity = 0.65;
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Color.FromArgb(25, 25, 25);
        ForeColor = Color.White;
        Size = BlinkNoticeSize;

        _noticeFont = new Font(
            SystemFonts.MessageBoxFont?.FontFamily ?? FontFamily.GenericSansSerif,
            20,
            FontStyle.Bold);
        _label = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = ForeColor,
            Font = _noticeFont
        };
        Controls.Add(_label);
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            const int WS_EX_TOOLWINDOW = 0x00000080;
            const int WS_EX_NOACTIVATE = 0x08000000;
            var parameters = base.CreateParams;
            parameters.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
            return parameters;
        }
    }

    public void ShowNotice(string text, bool isBreak = false)
    {
        UpdateNotice(text);
        Size = isBreak ? BreakNoticeSize : BlinkNoticeSize;

        // Work in this monitor's coordinate space, including negative origins.
        Rectangle area = _screen.WorkingArea;
        Location = new Point(
            area.Left + (area.Width - Width) / 2,
            area.Bottom - Height - BottomMargin);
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
