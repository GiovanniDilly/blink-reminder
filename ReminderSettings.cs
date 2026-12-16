using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BlinkReminder;

/// <summary>User choices made in the tray menu, stored as a JSON file in the user profile.</summary>
internal sealed class ReminderSettings
{
    public static readonly string DefaultPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "BlinkReminder",
        "settings.json");

    public static readonly int[] WalkIntervalOptions = [60, 30];

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false) }
    };

    private readonly string _path;
    private readonly Dictionary<Reminder, AlertLevel> _levels = new()
    {
        [Reminder.Blink] = AlertLevel.Discreet,
        [Reminder.Calf] = AlertLevel.Faint,
        [Reminder.EyeBreak] = AlertLevel.Normal,
        [Reminder.Walk] = AlertLevel.Strong
    };

    private ReminderSettings(string path) => _path = path;

    public int WalkIntervalMinutes { get; set; } = WalkIntervalOptions[0];

    public bool HoldInFullScreen { get; set; } = true;

    public AlertLevel this[Reminder reminder]
    {
        get => _levels[reminder];
        set => _levels[reminder] = value;
    }

    /// <summary>Reads the file. A missing, unreadable or invalid file results in the default choices.</summary>
    public static ReminderSettings Load(string path)
    {
        var settings = new ReminderSettings(path);
        StoredSettings? stored;
        try
        {
            stored = JsonSerializer.Deserialize<StoredSettings>(File.ReadAllText(path), JsonOptions);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return settings;
        }

        if (stored is null)
            return settings;

        foreach (var (reminder, level) in stored.Levels ?? [])
            settings[reminder] = level;
        if (WalkIntervalOptions.Contains(stored.WalkIntervalMinutes))
            settings.WalkIntervalMinutes = stored.WalkIntervalMinutes;
        settings.HoldInFullScreen = stored.HoldInFullScreen;
        return settings;
    }

    public bool TrySave()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            var stored = new StoredSettings(_levels, WalkIntervalMinutes, HoldInFullScreen);
            File.WriteAllText(_path, JsonSerializer.Serialize(stored, JsonOptions));
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private sealed record StoredSettings(
        Dictionary<Reminder, AlertLevel>? Levels,
        int WalkIntervalMinutes = 60,
        bool HoldInFullScreen = true);
}
