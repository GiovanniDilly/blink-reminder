using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace BlinkReminder;

/// <summary>What the menu needs to know each time it opens.</summary>
internal sealed record TrayMenuState(bool IsSilenced, bool IsBreakActive, bool CanPostponeWalk);

/// <summary>The tray icon and its menu. It only reports choices; the context decides what to do.</summary>
internal sealed class TrayMenu : IDisposable
{
    private static readonly (AlertLevel Level, string Text)[] LevelOptions =
    [
        (AlertLevel.Off, "Desligado"),
        (AlertLevel.Faint, "Quase invisível"),
        (AlertLevel.Discreet, "Discreto"),
        (AlertLevel.Normal, "Normal"),
        (AlertLevel.Strong, "Forte")
    ];

    private readonly ReminderSettings _settings;
    private readonly Func<TrayMenuState> _getState;
    private readonly ContextMenuStrip _menu = new();
    private readonly List<ToolStripItem> _startItems = [];
    private readonly List<(ToolStripMenuItem Item, Func<bool> IsChecked)> _choices = [];
    private readonly ToolStripItem _endBreakItem;
    private readonly ToolStripItem _postponeItem;
    private readonly ToolStripItem _silenceItem;
    private readonly Icon? _exeIcon;
    private readonly NotifyIcon _trayIcon;
    private bool _disposed;

    public TrayMenu(ReminderSettings settings, Func<TrayMenuState> getState)
    {
        _settings = settings;
        _getState = getState;

        foreach (Reminder reminder in Enum.GetValues<Reminder>())
            _menu.Items.Add(CreateReminderMenu(reminder));
        _menu.Items.Add(new ToolStripSeparator());
        _endBreakItem = _menu.Items.Add("Encerrar pausa", null, (_, _) => EndBreakRequested?.Invoke());
        _postponeItem = _menu.Items.Add(
            $"Adiar caminhada por {ReminderScheduler.PostponeDelay.TotalMinutes} minutos",
            null,
            (_, _) => PostponeRequested?.Invoke());
        _menu.Items.Add(new ToolStripSeparator());
        _silenceItem = _menu.Items.Add("", null, (_, _) => SilenceToggled?.Invoke());
        AddChoice(_menu.Items, "Segurar avisos em tela cheia",
            () => _settings.HoldInFullScreen, () => HoldInFullScreenToggled?.Invoke());
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("Sair", null, (_, _) => ExitRequested?.Invoke());
        _menu.Opening += (_, _) => Refresh();

        _exeIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        _trayIcon = new NotifyIcon
        {
            Icon = _exeIcon ?? SystemIcons.Information,
            ContextMenuStrip = _menu
        };
        Refresh();
        _trayIcon.Visible = true;
    }

    public event Action<Reminder>? StartRequested;
    public event Action<Reminder, AlertLevel>? LevelSelected;
    public event Action<int>? WalkIntervalSelected;
    public event Action? EndBreakRequested;
    public event Action? PostponeRequested;
    public event Action? SilenceToggled;
    public event Action? HoldInFullScreenToggled;
    public event Action? ExitRequested;

    /// <summary>Brings the items and the icon text in line with the current state.</summary>
    public void Refresh()
    {
        if (_disposed)
            return;

        TrayMenuState state = _getState();
        foreach (ToolStripItem item in _startItems)
            item.Enabled = !state.IsSilenced;
        foreach (var (item, isChecked) in _choices)
            item.Checked = isChecked();
        _endBreakItem.Enabled = state.IsBreakActive;
        _postponeItem.Enabled = state.CanPostponeWalk;
        _silenceItem.Text = state.IsSilenced ? "Retomar lembretes" : "Silenciar por 30 minutos";
        _trayIcon.Text = state.IsSilenced ? "Blink Reminder (silenciado)" : "Blink Reminder";
    }

    public void ShowWarning(string text)
    {
        if (!_disposed)
            _trayIcon.ShowBalloonTip(5000, "Blink Reminder", text, ToolTipIcon.Warning);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _menu.Dispose();
        _exeIcon?.Dispose();
    }

    private ToolStripMenuItem CreateReminderMenu(Reminder reminder)
    {
        ReminderInfo info = ReminderInfo.For(reminder);
        var menu = new ToolStripMenuItem(info.MenuText);
        ToolStripItemCollection items = menu.DropDownItems;

        _startItems.Add(items.Add(info.StartText, null, (_, _) => StartRequested?.Invoke(reminder)));
        items.Add(new ToolStripSeparator());
        foreach (var (level, text) in LevelOptions)
            AddChoice(items, text, () => _settings[reminder] == level, () => LevelSelected?.Invoke(reminder, level));

        if (reminder == Reminder.Walk)
        {
            items.Add(new ToolStripSeparator());
            foreach (int minutes in ReminderSettings.WalkIntervalOptions)
            {
                AddChoice(items, $"A cada {minutes} minutos",
                    () => _settings.WalkIntervalMinutes == minutes, () => WalkIntervalSelected?.Invoke(minutes));
            }
        }
        return menu;
    }

    private void AddChoice(ToolStripItemCollection items, string text, Func<bool> isChecked, Action select)
    {
        var item = new ToolStripMenuItem(text, null, (_, _) => select());
        items.Add(item);
        _choices.Add((item, isChecked));
    }
}
