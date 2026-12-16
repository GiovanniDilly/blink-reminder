using System;
using System.Threading;
using System.Windows.Forms;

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
        using var context = new BlinkReminderContext(ReminderSettings.Load(ReminderSettings.DefaultPath));
        Application.Run(context);
        GC.KeepAlive(mutex);
    }
}
