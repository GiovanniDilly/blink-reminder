using System;
using System.Runtime.InteropServices;

namespace BlinkReminder;

/// <summary>Reads from Windows whether the user is present and whether notices are welcome.</summary>
internal static class UserActivity
{
    /// <summary>Time since the last keyboard or mouse input in this session.</summary>
    public static TimeSpan IdleTime
    {
        get
        {
            var info = new LastInputInfo { Size = (uint)Marshal.SizeOf<LastInputInfo>() };
            if (!GetLastInputInfo(ref info))
                return TimeSpan.Zero;

            // Both values are 32-bit tick counts that wrap around, so subtract before widening.
            int milliseconds = unchecked((int)(GetTickCount() - info.Time));
            return TimeSpan.FromMilliseconds(Math.Max(0, milliseconds));
        }
    }

    /// <summary>Whether a full-screen application, game or presentation is running.</summary>
    public static bool IsFullScreen =>
        SHQueryUserNotificationState(out NotificationState state) == 0
        && state is NotificationState.Busy
            or NotificationState.RunningDirect3DFullScreen
            or NotificationState.PresentationMode;

    private enum NotificationState
    {
        Busy = 2,
        RunningDirect3DFullScreen = 3,
        PresentationMode = 4
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct LastInputInfo
    {
        public uint Size;
        public uint Time;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetLastInputInfo(ref LastInputInfo info);

    [DllImport("kernel32.dll")]
    private static extern uint GetTickCount();

    [DllImport("shell32.dll")]
    private static extern int SHQueryUserNotificationState(out NotificationState state);
}
