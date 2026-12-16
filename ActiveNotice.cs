using System;

namespace BlinkReminder;

internal enum NoticeOrigin
{
    Automatic,
    Manual,
    Preview
}

/// <summary>The notice currently on screen. Times are positions on the application clock.</summary>
internal sealed record ActiveNotice(
    Reminder Reminder,
    NoticeOrigin Origin,
    AlertLevel Level,
    int Variant,
    TimeSpan StartedAt,
    TimeSpan VisibleFor)
{
    private static readonly TimeSpan PreviewDuration = TimeSpan.FromSeconds(6);

    // A thin line without text takes longer to be noticed.
    private static readonly TimeSpan MinimumFaintDuration = TimeSpan.FromSeconds(12);

    private ReminderInfo Info => ReminderInfo.For(Reminder);

    /// <summary>Whether this is a real break, which other notices must not interrupt.</summary>
    public bool IsBreak => Info.IsBreak && Origin != NoticeOrigin.Preview;

    public static ActiveNotice Create(
        Reminder reminder, NoticeOrigin origin, AlertLevel level, int variant, TimeSpan now)
    {
        TimeSpan visibleFor = origin == NoticeOrigin.Preview ? PreviewDuration : ReminderInfo.For(reminder).Duration;
        if (level == AlertLevel.Faint && visibleFor < MinimumFaintDuration)
            visibleFor = MinimumFaintDuration;
        return new ActiveNotice(reminder, origin, level, variant, now, visibleFor);
    }

    public bool IsOver(TimeSpan now) => now - StartedAt >= VisibleFor;

    public string TextAt(TimeSpan now)
    {
        string phrase = Info.Phrases[Variant % Info.Phrases.Length];
        if (!Info.IsBreak)
            return phrase;

        TimeSpan left = Info.Duration - (now - StartedAt);
        int seconds = Math.Max(0, (int)Math.Ceiling(left.TotalSeconds));
        string countdown = Info.Duration >= TimeSpan.FromMinutes(1)
            ? $"{seconds / 60}:{seconds % 60:00}"
            : $"{seconds} s";
        return $"{phrase}  •  {countdown}";
    }

    public NoticeView ViewAt(TimeSpan now) =>
        new(TextAt(now), Info.Accents[Variant % Info.Accents.Length], Level, Info.IsBreak);
}
