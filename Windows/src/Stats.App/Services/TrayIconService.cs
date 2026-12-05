using System.Drawing;
using System.Windows.Forms;
using Stats.App.Resources;
using Stats.Core.Localization;
using Stats.Core.Models;
using Stats.Core.Settings;

namespace Stats.App.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly SettingsStore _store;
    private readonly Icon _defaultAppIcon;
    private Icon? _currentDynamicIcon;

    public event Action? OpenCombinedPopupRequested;
    public event Action<ModuleType?>? OpenSettingsRequested;
    public event Action? ToggleStatusBarRequested;
    public event Action? TogglePauseRequested;
    public event Action? QuitRequested;

    public TrayIconService(SettingsStore store)
    {
        _store = store;
        _defaultAppIcon = AppIconGenerator.CreateAppIcon(32);

        _notifyIcon = new NotifyIcon
        {
            Icon = _defaultAppIcon,
            Text = "Stats for Windows",
            Visible = store.Current.ShowTrayIcon
        };

        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                OpenCombinedPopupRequested?.Invoke();
            }
        };
        _notifyIcon.MouseDoubleClick += (_, _) => OpenSettingsRequested?.Invoke(null);

        RebuildContextMenu();
    }

    public void RebuildContextMenu()
    {
        var menu = new ContextMenuStrip();
        var s = _store.Current;

        var openPortal = new ToolStripMenuItem(Localizer.T("Combined modules"));
        openPortal.Click += (_, _) => OpenCombinedPopupRequested?.Invoke();
        menu.Items.Add(openPortal);

        var openSettings = new ToolStripMenuItem(Localizer.T("Settings"));
        openSettings.Click += (_, _) => OpenSettingsRequested?.Invoke(null);
        menu.Items.Add(openSettings);

        menu.Items.Add(new ToolStripSeparator());

        var toggleBar = new ToolStripMenuItem(Localizer.T("Show floating status bar"))
        {
            Checked = s.ShowStatusBar
        };
        toggleBar.Click += (_, _) => ToggleStatusBarRequested?.Invoke();
        menu.Items.Add(toggleBar);

        var togglePause = new ToolStripMenuItem(Localizer.T(s.Paused ? "Resume Stats" : "Pause Stats"));
        togglePause.Click += (_, _) => TogglePauseRequested?.Invoke();
        menu.Items.Add(togglePause);

        menu.Items.Add(new ToolStripSeparator());

        var quit = new ToolStripMenuItem(Localizer.T("Quit Stats"));
        quit.Click += (_, _) => QuitRequested?.Invoke();
        menu.Items.Add(quit);

        _notifyIcon.ContextMenuStrip?.Dispose();
        _notifyIcon.ContextMenuStrip = menu;
        _notifyIcon.Visible = s.ShowTrayIcon;
    }

    public void UpdateTelemetry(TelemetryHub hub)
    {
        var s = _store.Current;
        _notifyIcon.Visible = s.ShowTrayIcon;
        if (!s.ShowTrayIcon) return;

        var cpuPct = (int)Math.Round(hub.Cpu.TotalUsage * 100);
        var ramPct = (int)Math.Round(hub.Ram.UsageRatio * 100);
        var tip = $"Stats · CPU {cpuPct}% · RAM {ramPct}%";
        _notifyIcon.Text = tip.Length > 63 ? tip[..63] : tip;

        Icon? nextIcon = null;
        if (s.TrayIconMode == "cpu")
        {
            var c = cpuPct >= 80 ? Color.FromArgb(255, 69, 58) : cpuPct >= 50 ? Color.FromArgb(255, 159, 10) : Color.FromArgb(48, 209, 88);
            nextIcon = AppIconGenerator.CreateMetricTrayIcon("CPU", cpuPct, c);
        }
        else if (s.TrayIconMode == "ram")
        {
            var c = ramPct >= 85 ? Color.FromArgb(255, 69, 58) : ramPct >= 65 ? Color.FromArgb(255, 159, 10) : Color.FromArgb(10, 132, 255);
            nextIcon = AppIconGenerator.CreateMetricTrayIcon("RAM", ramPct, c);
        }

        if (nextIcon is not null)
        {
            _notifyIcon.Icon = nextIcon;
            _currentDynamicIcon?.Dispose();
            _currentDynamicIcon = nextIcon;
        }
        else if (_notifyIcon.Icon != _defaultAppIcon)
        {
            _notifyIcon.Icon = _defaultAppIcon;
            _currentDynamicIcon?.Dispose();
            _currentDynamicIcon = null;
        }
    }

    public void ShowBalloon(string title, string message)
    {
        if (!_notifyIcon.Visible) return;
        _notifyIcon.ShowBalloonTip(4000, $"Stats · {title}", message, ToolTipIcon.Warning);
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.ContextMenuStrip?.Dispose();
        _notifyIcon.Dispose();
        _currentDynamicIcon?.Dispose();
        _defaultAppIcon.Dispose();
    }
}
