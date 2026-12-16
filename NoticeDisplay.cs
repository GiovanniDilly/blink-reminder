using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using UiTimer = System.Windows.Forms.Timer;

namespace BlinkReminder;

/// <summary>What the notice looks like, regardless of which monitors exist.</summary>
internal sealed record NoticeView(string Text, Color Accent, AlertLevel Level, bool IsBreak);

/// <summary>Shows one notice at a time on every monitor and follows changes in the monitor setup.</summary>
internal sealed class NoticeDisplay : IDisposable
{
    private const double FaintOpacity = 0.35;
    private static readonly TimeSpan PulseDuration = TimeSpan.FromSeconds(2.6);

    private readonly UiTimer _pulseTimer = new() { Interval = 25 };
    private readonly Stopwatch _pulseClock = new();
    private readonly List<(BlinkForm Notice, EdgeForm Edge)> _forms = [];
    private readonly SynchronizationContext _uiContext;
    private NoticeView? _view;
    private bool _disposed;

    public NoticeDisplay()
    {
        RefreshScreens();
        _pulseTimer.Tick += (_, _) => UpdateEdges();

        // Creating the forms above installed the WinForms synchronization context.
        _uiContext = SynchronizationContext.Current!;
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
    }

    public void Show(NoticeView view)
    {
        _view = view;
        _pulseClock.Restart();
        ApplyView();
    }

    public void UpdateText(string text)
    {
        if (_view is null || _view.Text == text)
            return;

        _view = _view with { Text = text };
        foreach (var (notice, _) in _forms)
            notice.UpdateNotice(text);
    }

    public void Hide()
    {
        _view = null;
        _pulseTimer.Stop();
        _pulseClock.Reset();
        foreach (var (notice, edge) in _forms)
        {
            notice.Hide();
            edge.Hide();
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        _pulseTimer.Dispose();
        DisposeForms();
    }

    private void ApplyView()
    {
        if (_view is not { } view)
            return;

        foreach (var (notice, _) in _forms)
        {
            if (view.Level == AlertLevel.Faint)
                notice.Hide();
            else
                notice.ShowNotice(view.Text, view.Accent, view.IsBreak, isLarge: view.Level == AlertLevel.Strong);
        }
        UpdateEdges();
    }

    private void UpdateEdges()
    {
        if (_view is not { } view)
            return;

        double opacity = EdgeOpacity(view.Level, _pulseClock.Elapsed);
        foreach (var (_, edge) in _forms)
        {
            if (opacity > 0)
                edge.ShowEdge(view.Level, view.Accent, opacity);
            else
                edge.Hide();
        }
        _pulseTimer.Enabled = opacity > 0 && view.Level != AlertLevel.Faint;
    }

    /// <summary>Opacity of the edge at a given moment, or zero once there is nothing left to show.</summary>
    private static double EdgeOpacity(AlertLevel level, TimeSpan elapsed)
    {
        int pulses = level switch
        {
            AlertLevel.Normal => 1,
            AlertLevel.Strong => 3,
            _ => 0
        };
        if (level == AlertLevel.Faint)
            return FaintOpacity;

        double progress = elapsed / PulseDuration;
        if (progress >= pulses)
            return 0;

        // Rise quickly, hold the highlight briefly, then fade out.
        progress %= 1;
        return 0.98 * Math.Min(1, Math.Min(0.30 + progress / 0.14, (1 - progress) / 0.40));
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
        foreach (Screen screen in Screen.AllScreens)
            _forms.Add((new BlinkForm(screen), new EdgeForm(screen)));
        ApplyView();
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
}
