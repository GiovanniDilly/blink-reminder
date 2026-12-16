using System;
using System.Drawing;

namespace BlinkReminder;

internal enum Reminder
{
    Blink,
    Calf,
    EyeBreak,
    Walk
}

internal enum AlertLevel
{
    Off,
    Faint,
    Discreet,
    Normal,
    Strong
}

/// <summary>Texts, colors and default timing of one reminder.</summary>
/// <param name="RepeatsPerVariant">How many notices keep the same phrase and color before they change.</param>
internal sealed record ReminderInfo(
    string MenuText,
    string StartText,
    TimeSpan Interval,
    TimeSpan Duration,
    bool IsBreak,
    int RepeatsPerVariant,
    string[] Phrases,
    Color[] Accents)
{
    private static readonly ReminderInfo Blink = new(
        "Piscar",
        "Lembrar de piscar agora",
        TimeSpan.FromMinutes(2),
        TimeSpan.FromSeconds(6),
        IsBreak: false,
        RepeatsPerVariant: 10,
        ["PISQUE", "PISQUE DEVAGAR", "FECHE E ABRA OS OLHOS"],
        [Color.FromArgb(105, 206, 255), Color.FromArgb(90, 225, 225), Color.FromArgb(140, 185, 255)]);

    private static readonly ReminderInfo Calf = new(
        "Panturrilha",
        "Mexer os calcanhares agora",
        TimeSpan.FromMinutes(5),
        TimeSpan.FromMinutes(1),
        IsBreak: false,
        RepeatsPerVariant: 10,
        ["MEXA OS CALCANHARES", "BATA OS CALCANHARES", "BALANCE AS PERNAS"],
        [Color.FromArgb(120, 230, 150), Color.FromArgb(175, 235, 110), Color.FromArgb(80, 225, 185)]);

    private static readonly ReminderInfo EyeBreak = new(
        "20-20-20",
        "Iniciar 20-20-20 agora",
        TimeSpan.FromMinutes(20),
        TimeSpan.FromSeconds(20),
        IsBreak: true,
        RepeatsPerVariant: 1,
        ["OLHE PARA LONGE", "TIRE OS OLHOS DA TELA", "OLHE ALGO DISTANTE"],
        [Color.FromArgb(190, 170, 255), Color.FromArgb(225, 165, 255), Color.FromArgb(165, 180, 255)]);

    private static readonly ReminderInfo Walk = new(
        "Levantar e andar",
        "Levantar e andar agora",
        TimeSpan.FromMinutes(60),
        TimeSpan.FromMinutes(5),
        IsBreak: true,
        RepeatsPerVariant: 1,
        ["LEVANTE E ANDE", "HORA DE CAMINHAR", "DÊ UMA VOLTA"],
        [Color.FromArgb(255, 190, 90), Color.FromArgb(255, 160, 110), Color.FromArgb(255, 215, 110)]);

    public static ReminderInfo For(Reminder reminder) => reminder switch
    {
        Reminder.Blink => Blink,
        Reminder.Calf => Calf,
        Reminder.EyeBreak => EyeBreak,
        Reminder.Walk => Walk,
        _ => throw new ArgumentOutOfRangeException(nameof(reminder))
    };
}
