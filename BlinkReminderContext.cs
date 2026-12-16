using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows.Forms;
using UiTimer = System.Windows.Forms.Timer;

namespace BlinkReminder;

/// <summary>Coordinates the schedule, the notice on screen and the tray menu.</summary>
internal sealed class BlinkReminderContext : ApplicationContext
{
    private static readonly TimeSpan SilenceDuration = TimeSpan.FromMinutes(30);

    // Being away for as long as the walking break takes is as good as taking it.
    private static readonly TimeSpan NaturalBreak = ReminderInfo.For(Reminder.Walk).Duration;

    private readonly UiTimer _scheduleTimer = new() { Interval = 1000 };
    private readonly UiTimer _noticeTimer = new() { Interval = 200 };
    private readonly UiTimer _silenceTimer = new() { Interval = (int)SilenceDuration.TotalMilliseconds };
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly Dictionary<Reminder, int> _shownCount = [];
    private readonly ReminderSettings _settings;
    private readonly ReminderScheduler _scheduler;
    private readonly NoticeDisplay _display;
    private readonly TrayMenu _tray;
    private ActiveNotice? _active;
    private TimeSpan _lastScheduleCheck;
    private bool _disposed;

    public BlinkReminderContext(ReminderSettings settings)
    {
        _settings = settings;
        _scheduler = new ReminderScheduler(TimeSpan.FromMinutes(settings.WalkIntervalMinutes), Now);
        _display = new NoticeDisplay();

        _tray = new TrayMenu(settings, GetMenuState);
        _tray.StartRequested += reminder => StartNotice(reminder, NoticeOrigin.Manual);
        _tray.LevelSelected += SelectLevel;
        _tray.WalkIntervalSelected += SelectWalkInterval;
        _tray.EndBreakRequested += EndBreak;
        _tray.PostponeRequested += PostponeWalk;
        _tray.SilenceToggled += ToggleSilence;
        _tray.HoldInFullScreenToggled += ToggleHoldInFullScreen;
        _tray.ExitRequested += ExitThread;

        _scheduleTimer.Tick += (_, _) => CheckSchedule();
        _noticeTimer.Tick += (_, _) => UpdateNotice();
        _silenceTimer.Tick += (_, _) => ResumeReminders();
        _scheduleTimer.Start();
    }

    private TimeSpan Now => _clock.Elapsed;

    private bool IsSilenced => _silenceTimer.Enabled;

    private bool IsBreakActive => _active is { IsBreak: true };

    private bool CanPostponeWalk =>
        _active is { IsBreak: true, Reminder: Reminder.Walk } && _scheduler.CanPostponeWalk;

    private TrayMenuState GetMenuState() => new(IsSilenced, IsBreakActive, CanPostponeWalk);

    private void CheckSchedule()
    {
        TimeSpan now = Now;
        TimeSpan sinceLastCheck = now - _lastScheduleCheck;
        _lastScheduleCheck = now;
        if (sinceLastCheck >= NaturalBreak)
        {
            // The clock keeps running while the computer sleeps, but this timer does not.
            _scheduler.RestartAll(now);
            return;
        }

        if (UserActivity.IdleTime >= NaturalBreak)
        {
            _scheduler.RegisterAbsence(now);
            if (_active is { IsBreak: true, Reminder: Reminder.Walk })
                FinishNotice();
        }

        if (_settings.HoldInFullScreen && UserActivity.IsFullScreen)
        {
            if (_active is { Origin: NoticeOrigin.Automatic } interrupted)
            {
                ClearNotice();
                if (interrupted.IsBreak)
                    _scheduler.RepeatBreak(interrupted.Reminder, now);
            }
            return;
        }

        if (_active is null && !IsSilenced
            && _scheduler.NextDue(now, reminder => _settings[reminder] != AlertLevel.Off) is { } due)
        {
            StartNotice(due, NoticeOrigin.Automatic);
        }
    }

    private void StartNotice(Reminder reminder, NoticeOrigin origin)
    {
        if (IsBreakActive || (IsSilenced && origin != NoticeOrigin.Preview))
            return;

        ClearNotice();
        TimeSpan now = Now;
        int shown = _shownCount.GetValueOrDefault(reminder);
        int variant = shown / ReminderInfo.For(reminder).RepeatsPerVariant;
        if (origin != NoticeOrigin.Preview)
        {
            _shownCount[reminder] = shown + 1;
            _scheduler.Restart(reminder, now);
        }

        // A reminder that is turned off can still be requested from the menu.
        AlertLevel level = _settings[reminder] == AlertLevel.Off ? AlertLevel.Normal : _settings[reminder];
        _active = ActiveNotice.Create(reminder, origin, level, variant, now);
        _display.Show(_active.ViewAt(now));
        _noticeTimer.Start();
    }

    private void UpdateNotice()
    {
        if (_active is not { } notice)
            return;

        TimeSpan now = Now;
        if (notice.IsOver(now))
            FinishNotice();
        else
            _display.UpdateText(notice.TextAt(now));
    }

    private void FinishNotice()
    {
        ActiveNotice? finished = _active;
        ClearNotice();
        if (finished is { IsBreak: true })
            _scheduler.FinishBreak(finished.Reminder, Now);
    }

    private void ClearNotice()
    {
        _active = null;
        _noticeTimer.Stop();
        _display.Hide();
    }

    private void EndBreak()
    {
        if (IsBreakActive)
            FinishNotice();
    }

    private void PostponeWalk()
    {
        if (!CanPostponeWalk)
            return;

        ClearNotice();
        _scheduler.PostponeWalk(Now);
    }

    private void SelectLevel(Reminder reminder, AlertLevel level)
    {
        bool wasOff = _settings[reminder] == AlertLevel.Off;
        _settings[reminder] = level;
        SaveSettings();
        if (wasOff)
            _scheduler.Restart(reminder, Now);

        if (level == AlertLevel.Off)
        {
            if (_active?.Reminder == reminder)
                FinishNotice();
        }
        else if (_active is { IsBreak: true } current)
        {
            // Never replace a break with a preview; restyle it if it is the one being changed.
            if (current.Reminder == reminder)
            {
                _active = current with { Level = level };
                _display.Show(_active.ViewAt(Now));
            }
        }
        else
        {
            StartNotice(reminder, NoticeOrigin.Preview);
        }
    }

    private void SelectWalkInterval(int minutes)
    {
        _settings.WalkIntervalMinutes = minutes;
        SaveSettings();
        _scheduler.SetWalkInterval(TimeSpan.FromMinutes(minutes), Now);
    }

    private void ToggleHoldInFullScreen()
    {
        _settings.HoldInFullScreen = !_settings.HoldInFullScreen;
        SaveSettings();
    }

    private void SaveSettings()
    {
        if (!_settings.TrySave())
            _tray.ShowWarning("Não foi possível salvar as preferências. Elas valem até o aplicativo ser fechado.");
    }

    private void ToggleSilence()
    {
        if (IsSilenced)
        {
            ResumeReminders();
            return;
        }

        _silenceTimer.Start();
        if (!IsBreakActive)
            ClearNotice();
        _tray.Refresh();
    }

    private void ResumeReminders()
    {
        _silenceTimer.Stop();
        _scheduler.RestartAll(Now);
        _tray.Refresh();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            _scheduleTimer.Dispose();
            _noticeTimer.Dispose();
            _silenceTimer.Dispose();
            _tray.Dispose();
            _display.Dispose();
        }

        base.Dispose(disposing);
    }
}
