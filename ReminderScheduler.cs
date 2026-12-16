using System;
using System.Collections.Generic;

namespace BlinkReminder;

/// <summary>Decides which reminder is due. It has no timers: the caller supplies the current time.</summary>
internal sealed class ReminderScheduler
{
    public static readonly TimeSpan PostponeDelay = TimeSpan.FromMinutes(15);

    // Breaks come first, and the short blink notice goes before the one-minute calf notice.
    private static readonly Reminder[] Priority =
        [Reminder.Walk, Reminder.EyeBreak, Reminder.Blink, Reminder.Calf];

    private readonly Dictionary<Reminder, TimeSpan> _dueAt = [];
    private TimeSpan _walkInterval;

    public ReminderScheduler(TimeSpan walkInterval, TimeSpan now)
    {
        _walkInterval = walkInterval;
        RestartAll(now);
    }

    /// <summary>A walking break can be postponed once. Taking a break allows it again.</summary>
    public bool CanPostponeWalk { get; private set; }

    public Reminder? NextDue(TimeSpan now, Func<Reminder, bool> isEnabled)
    {
        foreach (Reminder reminder in Priority)
        {
            if (now >= _dueAt[reminder] && isEnabled(reminder))
                return reminder;
        }
        return null;
    }

    public void Restart(Reminder reminder, TimeSpan now)
    {
        TimeSpan interval = reminder == Reminder.Walk ? _walkInterval : ReminderInfo.For(reminder).Interval;
        _dueAt[reminder] = now + interval;
    }

    public void RestartAll(TimeSpan now)
    {
        foreach (Reminder reminder in Priority)
            Restart(reminder, now);
        CanPostponeWalk = true;
    }

    public void SetWalkInterval(TimeSpan interval, TimeSpan now)
    {
        _walkInterval = interval;
        Restart(Reminder.Walk, now);
    }

    /// <summary>The user is away from the computer, which counts as the walking break.</summary>
    public void RegisterAbsence(TimeSpan now)
    {
        Restart(Reminder.Walk, now);
        CanPostponeWalk = true;
    }

    public void FinishBreak(Reminder reminder, TimeSpan now)
    {
        if (reminder == Reminder.Walk)
            RestartAll(now);
        else
            Restart(Reminder.Blink, now);
    }

    /// <summary>Repeats a break that could not be completed, as soon as notices are allowed again.</summary>
    public void RepeatBreak(Reminder reminder, TimeSpan now) => _dueAt[reminder] = now;

    public void PostponeWalk(TimeSpan now)
    {
        // Restart the others too, so that postponing does not immediately bring up another notice.
        RestartAll(now);
        _dueAt[Reminder.Walk] = now + PostponeDelay;
        CanPostponeWalk = false;
    }
}
