using System.IO;
using System.Windows;
using Microsoft.Win32;
using Stats.App.Services;
using Stats.App.Views;
using Stats.App.Views.Popups;
using Stats.Core.Localization;
using Stats.Core.Models;
using Stats.Core.Settings;
using Application = System.Windows.Application;

namespace Stats.App;

public partial class App : Application
{
    private Mutex? _singleInstanceMutex;
    private SettingsStore? _store;
    private TelemetryHub? _hub;
    private StatusBarWindow? _statusBar;
    private PopupWindow? _popupWindow;
    private SettingsWindow? _settingsWindow;
    private TrayIconService? _tray;

    private readonly Dictionary<ModuleType, IPopupContent> _popupViews = [];

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstanceMutex = new Mutex(true, @"Local\StatsWindowsSingleInstanceMutex", out var createdNew);
        if (!createdNew)
        {
            Shutdown();
            return;
        }

        var args = e.Args;
        _store = new SettingsStore();
        if (args.Contains("--reset", StringComparer.OrdinalIgnoreCase))
        {
            _store.Reset();
        }

        Localizer.Language = _store.Current.Language;
        ThemeManager.SetTheme(_store.Current.Theme);

        // First-run setup wizard (skip if --skip-setup flag passed for automation/headless testing)
        if (!_store.Current.FirstRunCompleted && !args.Contains("--skip-setup", StringComparer.OrdinalIgnoreCase))
        {
            var wizard = new SetupWizardWindow(_store);
            var ok = wizard.ShowDialog();
            if (ok != true)
            {
                _store.Current.FirstRunCompleted = true;
                _store.Save();
            }
        }

        _hub = new TelemetryHub(_store);
        _popupWindow = new PopupWindow(_hub);
        _popupWindow.OpenSettingsRequested += OpenSettings;

        _statusBar = new StatusBarWindow(_hub, _store);
        _statusBar.ModuleClicked += OnStatusBarModuleClicked;
        _statusBar.OpenSettingsRequested += OpenSettings;
        _statusBar.TogglePauseRequested += TogglePause;
        _statusBar.QuitRequested += QuitApp;

        _tray = new TrayIconService(_store);
        _tray.OpenCombinedPopupRequested += OpenCombinedFromTray;
        _tray.OpenSettingsRequested += OpenSettings;
        _tray.ToggleStatusBarRequested += ToggleStatusBar;
        _tray.TogglePauseRequested += TogglePause;
        _tray.QuitRequested += QuitApp;

        _settingsWindow = new SettingsWindow(_hub, _store);
        _settingsWindow.AppearanceChanged += ApplyThemeAndLayout;
        _settingsWindow.FullUiRefreshRequested += RebuildAllUi;
        _settingsWindow.ToggleStatusBarRequested += ToggleStatusBar;
        _settingsWindow.TogglePauseRequested += TogglePause;
        _settingsWindow.QuitRequested += QuitApp;

        _store.Changed += () => Dispatcher.BeginInvoke(OnSettingsChanged);
        _hub.ModuleUpdated += mod => Dispatcher.BeginInvoke(() => OnModuleUpdated(mod));
        _hub.NotificationRaised += (title, msg) => Dispatcher.BeginInvoke(() => _tray?.ShowBalloon(title, msg));
        ThemeManager.ThemeChanged += () => Dispatcher.BeginInvoke(ApplyThemeAndLayout);
        SystemEvents.UserPreferenceChanged += OnSystemPreferenceChanged;
        SessionEnding += (_, _) => _hub?.Dispose();
        Exit += (_, _) => _hub?.Dispose();

        _hub.Start();

        if (_store.Current.ShowStatusBar)
            _statusBar.Show();

        if (args.Contains("--open-settings", StringComparer.OrdinalIgnoreCase))
            OpenSettings(null);

        var snapIdx = Array.FindIndex(args, a => a.Equals("--snapshot", StringComparison.OrdinalIgnoreCase));
        if (snapIdx >= 0 && snapIdx + 1 < args.Length)
        {
            var outDir = args[snapIdx + 1];
            _ = RunSnapshotDiagnosticsAsync(outDir);
        }
    }

    private async Task RunSnapshotDiagnosticsAsync(string outDir)
    {
        try
        {
            Directory.CreateDirectory(outDir);
            if (_hub is null || _store is null || _statusBar is null || _settingsWindow is null) return;

            // Poll twice with processes enabled so delta-based Top Processes populate
            foreach (var m in new[] { ModuleType.Cpu, ModuleType.Gpu, ModuleType.Ram, ModuleType.Disk, ModuleType.Sensors, ModuleType.Network, ModuleType.Clock })
                _hub.ForcePollModule(m);

            await Task.Delay(2000);
            foreach (var m in new[] { ModuleType.Cpu, ModuleType.Gpu, ModuleType.Ram, ModuleType.Disk, ModuleType.Network })
                _hub.ForcePollModule(m);
            await Task.Delay(1200);

            _statusBar.RebuildWidgets();
            _statusBar.RefreshAllWidgets();
            _statusBar.UpdateLayout();
            SaveVisual(_statusBar, Path.Combine(outDir, "01_status_bar.png"));

            // Render key popups inside PopupWindow
            void CapturePopup(ModuleType mod, string file)
            {
                var content = GetOrCreatePopupView(mod);
                _popupWindow!.ShowForModule(content, new Rect(500, 30, 60, 26));
                content.Refresh(_hub);
                _popupWindow.UpdateLayout();
                SaveVisual(_popupWindow, Path.Combine(outDir, file));
            }

            CapturePopup(ModuleType.Cpu, "02_popup_cpu.png");
            CapturePopup(ModuleType.Ram, "03_popup_ram.png");
            CapturePopup(ModuleType.Network, "04_popup_network.png");
            CapturePopup(ModuleType.Sensors, "05_popup_sensors.png");
            CapturePopup(ModuleType.Clock, "06_popup_clock.png");
            CapturePopup(ModuleType.Combined, "07_popup_combined.png");
            _popupWindow!.HidePopup();

            _settingsWindow.OpenModule(null);
            _settingsWindow.UpdateLayout();
            SaveVisual(_settingsWindow, Path.Combine(outDir, "08_settings_dashboard.png"));

            // Also verify Dark Theme rendering
            ThemeManager.SetTheme(AppThemeMode.Dark);
            ApplyThemeAndLayout();
            _statusBar.UpdateLayout();
            SaveVisual(_statusBar, Path.Combine(outDir, "11_dark_status_bar.png"));
            _settingsWindow.OpenAppSettings();
            _settingsWindow.UpdateLayout();
            SaveVisual(_settingsWindow, Path.Combine(outDir, "12_dark_settings_app.png"));
            ThemeManager.SetTheme(_store.Current.Theme);

            // Write telemetry summary report
            var lines = new List<string>
            {
                $"CPU: {_hub.Cpu.TotalUsage * 100:0.0}% | Temp={_hub.Cpu.TemperatureC?.ToString("0.0") ?? "n/a"} C | Freq={_hub.Cpu.FrequencyMHz?.ToString("0") ?? "n/a"} MHz | Power={_hub.Cpu.PowerWatts?.ToString("0.0") ?? "n/a"} W | Cores={_hub.Cpu.UsagePerCore.Length} | Procs={_hub.Cpu.TopProcesses.Count}",
                $"GPU: {_hub.Gpu.ActiveGpu?.Name ?? "none"} | Util={(_hub.Gpu.ActiveGpu?.Utilization ?? 0) * 100:0.0}% | Temp={_hub.Gpu.ActiveGpu?.TemperatureC?.ToString("0.0") ?? "n/a"} C | VRAM={_hub.Gpu.ActiveGpu?.VramUsedBytes ?? 0}/{_hub.Gpu.ActiveGpu?.VramTotalBytes ?? 0} | Power={_hub.Gpu.ActiveGpu?.PowerWatts?.ToString("0.0") ?? "n/a"} W",
                $"RAM: {_hub.Ram.UsedBytes / (1024.0 * 1024 * 1024):0.0} / {_hub.Ram.TotalBytes / (1024.0 * 1024 * 1024):0.0} GB ({_hub.Ram.UsageRatio * 100:0.0}%) | Pressure={_hub.Ram.PressureLevel}",
                $"Disk: Drives={_hub.Disk.Drives.Count} | Primary={_hub.Disk.PrimaryDrive?.Name} | SMART Temp={_hub.Disk.PrimaryDrive?.SmartTemperatureC?.ToString("0") ?? "n/a"} C | Health={_hub.Disk.PrimaryDrive?.SmartRemainingLifePct?.ToString("0") ?? "n/a"}%",
                $"Sensors: Total={_hub.Sensors.Sensors.Count} | Fans={_hub.Sensors.Fans.Count} | LHM={_hub.Sensors.HasHardwareDriverAccess}",
                $"Network: Adapter={_hub.Network.ActiveAdapter?.Name} ({_hub.Network.ActiveAdapter?.TypeName}) | LocalIP={_hub.Network.ActiveAdapter?.LocalIpv4} | PublicIP={_hub.Network.PublicIpv4 ?? "pending"} | Ping={_hub.Network.LatencyMs?.ToString("0") ?? "n/a"} ms",
                $"Battery: Present={_hub.Battery.IsPresent} | Level={_hub.Battery.Level * 100:0}%",
                $"Bluetooth: Devices={_hub.Bluetooth.Devices.Count} ({string.Join(", ", _hub.Bluetooth.Devices.Select(d => $"{d.Name}:{d.BatteryPercent?.ToString() ?? "?"}%"))})",
                $"Clock: Count={_hub.Clock.Clocks.Count}"
            };
            File.WriteAllLines(Path.Combine(outDir, "telemetry_report.txt"), lines);
        }
        finally
        {
            QuitApp();
        }
    }

    private static void SaveVisual(System.Windows.Media.Visual visual, string path)
    {
        if (visual is not FrameworkElement fe) return;
        fe.UpdateLayout();
        var w = Math.Max(1, (int)Math.Ceiling(fe.ActualWidth));
        var h = Math.Max(1, (int)Math.Ceiling(fe.ActualHeight));
        var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(w, h, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        rtb.Render(fe);
        var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
        enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
        using var fs = File.Create(path);
        enc.Save(fs);
    }

    private void OnModuleUpdated(ModuleType mod)
    {
        _statusBar?.RefreshModule(mod);
        _popupWindow?.RefreshIfVisible(mod);
        if (mod is ModuleType.Cpu or ModuleType.Ram && _hub is not null)
            _tray?.UpdateTelemetry(_hub);
    }

    private void OnSettingsChanged()
    {
        if (_store is null || _statusBar is null) return;
        _statusBar.RebuildWidgets();
        _statusBar.ApplyTheme();
        _statusBar.ApplyPosition();
        if (_store.Current.ShowStatusBar && !_statusBar.IsVisible)
            _statusBar.Show();
        else if (!_store.Current.ShowStatusBar && _statusBar.IsVisible)
            _statusBar.Hide();

        _tray?.RebuildContextMenu();
        if (_hub is not null) _tray?.UpdateTelemetry(_hub);
    }

    private void ApplyThemeAndLayout()
    {
        _statusBar?.ApplyTheme();
        _popupWindow?.ApplyTheme();
        _settingsWindow?.ApplyTheme();
    }

    private void RebuildAllUi()
    {
        _popupViews.Clear();
        _statusBar?.RebuildWidgets();
        _statusBar?.ApplyTheme();
        _tray?.RebuildContextMenu();
        _settingsWindow?.ApplyTheme();
    }

    private void OnStatusBarModuleClicked(ModuleType module, Rect anchor)
    {
        if (_popupWindow is null || _hub is null) return;
        if (_popupWindow.IsVisible && _popupWindow.CurrentModule == module)
        {
            _popupWindow.HidePopup();
            return;
        }
        var content = GetOrCreatePopupView(module);
        _popupWindow.ShowForModule(content, anchor);
    }

    private void OpenCombinedFromTray()
    {
        if (_popupWindow is null) return;
        var wa = SystemParameters.WorkArea;
        var anchor = new Rect(wa.Right - 180, wa.Bottom, 40, 2);
        var content = GetOrCreatePopupView(ModuleType.Combined);
        _popupWindow.ShowForModule(content, anchor);
    }

    private IPopupContent GetOrCreatePopupView(ModuleType module)
    {
        if (_popupViews.TryGetValue(module, out var existing))
            return existing;

        IPopupContent view = module switch
        {
            ModuleType.Cpu => new CpuPopupView(),
            ModuleType.Gpu => new GpuPopupView(),
            ModuleType.Ram => new RamPopupView(),
            ModuleType.Disk => new DiskPopupView(),
            ModuleType.Sensors => new SensorsPopupView(),
            ModuleType.Network => new NetworkPopupView(_hub!),
            ModuleType.Battery => new BatteryPopupView(),
            ModuleType.Bluetooth => new BluetoothPopupView(),
            ModuleType.Clock => new ClockPopupView(),
            _ => CreateCombinedPortalView()
        };

        _popupViews[module] = view;
        return view;
    }

    private CombinedPortalPopupView CreateCombinedPortalView()
    {
        var portal = new CombinedPortalPopupView();
        portal.ModuleSettingsClicked += mod =>
        {
            _popupWindow?.HidePopup();
            OpenSettings(mod);
        };
        return portal;
    }

    private void OpenSettings(ModuleType? module)
    {
        _settingsWindow?.OpenModule(module);
    }

    private void ToggleStatusBar()
    {
        if (_store is null) return;
        _store.Current.ShowStatusBar = !_store.Current.ShowStatusBar;
        _store.Save();
    }

    private void TogglePause()
    {
        if (_store is null) return;
        _store.Current.Paused = !_store.Current.Paused;
        _store.Save();
        _settingsWindow?.ApplyTheme();
    }

    private void OnSystemPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category == UserPreferenceCategory.General)
        {
            ThemeManager.RefreshSystemTheme();
        }
    }

    private void QuitApp()
    {
        SystemEvents.UserPreferenceChanged -= OnSystemPreferenceChanged;
        _hub?.Dispose();
        _tray?.Dispose();
        _statusBar?.Close();
        _popupWindow?.Close();
        _singleInstanceMutex?.ReleaseMutex();
        _singleInstanceMutex?.Dispose();
        Shutdown();
    }
}
