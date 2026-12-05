using System.Collections.Concurrent;
using Stats.Core.Models;
using Stats.Core.Settings;
using Stats.Hardware;

namespace Stats.App.Services;

public sealed class TelemetryHub : IDisposable
{
    public SettingsStore Store { get; }
    public HardwareMonitorHost HardwareHost { get; }
    public SystemInfoReader SystemInfo { get; }
    public StressTestRunner StressTest { get; }

    private readonly CpuReader _cpuReader;
    private readonly GpuReader _gpuReader;
    private readonly RamReader _ramReader;
    private readonly DiskReader _diskReader;
    private readonly SensorsReader _sensorsReader;
    private readonly NetworkReader _networkReader;
    private readonly BatteryReader _batteryReader;
    private readonly BluetoothReader _bluetoothReader;
    private readonly ClockReader _clockReader;

    private CancellationTokenSource? _cts;
    private Task? _loopTask;
    private int _tickCount;

    // Latest snapshots
    public CpuSnapshot Cpu { get; private set; } = new();
    public GpuSnapshot Gpu { get; private set; } = new();
    public RamSnapshot Ram { get; private set; } = new();
    public DiskSnapshot Disk { get; private set; } = new();
    public SensorsSnapshot Sensors { get; private set; } = new();
    public NetworkSnapshot Network { get; private set; } = new();
    public BatterySnapshot Battery { get; private set; } = new();
    public BluetoothSnapshot Bluetooth { get; private set; } = new();
    public ClockSnapshot Clock { get; private set; } = new();

    // Shared ring-buffer histories
    public LineChartData CpuHistory { get; } = new(180);
    public LineChartData GpuHistory { get; } = new(180);
    public LineChartData GpuMemoryHistory { get; } = new(180);
    public LineChartData RamHistory { get; } = new(180);
    public NetworkChartData DiskActivityHistory { get; } = new(180);
    public NetworkChartData NetworkBandwidthHistory { get; } = new(180);
    public GridChartData NetworkConnectivityHistory { get; } = new(90);
    public BatteryChartData BatteryHistory { get; } = new(240);
    public ConcurrentDictionary<string, LineChartData> SensorHistories { get; } = new();

    // Visibility gating for process readers (mirrors macOS Stats efficiency)
    public ModuleType? ActivePopupModule { get; set; }
    public bool SettingsWindowOpen { get; set; }

    // Notification breach tracking
    private readonly Dictionary<string, int> _breachCounts = [];
    private readonly HashSet<string> _notifiedAlerts = [];
    private bool? _lastInternetConnected;

    public event Action<ModuleType>? ModuleUpdated;
    public event Action<string, string>? NotificationRaised;

    public TelemetryHub(SettingsStore store)
    {
        Store = store;
        HardwareHost = new HardwareMonitorHost();
        SystemInfo = new SystemInfoReader();
        StressTest = new StressTestRunner();

        _cpuReader = new CpuReader(HardwareHost);
        _gpuReader = new GpuReader(HardwareHost, SystemInfo);
        _ramReader = new RamReader();
        _diskReader = new DiskReader(HardwareHost);
        _sensorsReader = new SensorsReader(HardwareHost);
        _networkReader = new NetworkReader();
        _batteryReader = new BatteryReader(HardwareHost);
        _bluetoothReader = new BluetoothReader();
        _clockReader = new ClockReader();

        _networkReader.ConnectivityProbed += connected =>
        {
            NetworkConnectivityHistory.Append(connected);
            var netCfg = Store.Current.GetModule(ModuleType.Network);
            if (netCfg.NotificationEnabled && netCfg.NotifyOnConnectionChange)
            {
                if (_lastInternetConnected.HasValue && _lastInternetConnected.Value != connected)
                {
                    NotificationRaised?.Invoke(
                        "Network",
                        connected ? "Internet connection restored" : "Internet connection lost"
                    );
                }
                _lastInternetConnected = connected;
            }
        };

        // Disable Battery automatically on desktop PCs if not present
        var initialBat = _batteryReader.Read();
        Battery = initialBat;
        if (!initialBat.IsPresent && !Store.Current.FirstRunCompleted)
        {
            Store.Current.GetModule(ModuleType.Battery).Enabled = false;
        }
    }

    public void Start()
    {
        if (_cts is not null) return;
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _loopTask = Task.Run(() => PollLoopAsync(token), token);
    }

    public void Stop()
    {
        _cts?.Cancel();
        try { _loopTask?.Wait(TimeSpan.FromSeconds(2)); } catch { }
        _cts?.Dispose();
        _cts = null;
        _loopTask = null;
    }

    public void ResetNetworkTotals()
    {
        _networkReader.ResetTotals();
        ModuleUpdated?.Invoke(ModuleType.Network);
    }

    public void RefreshPublicIp() => _networkReader.ForceRefreshPublicIp();

    public void ForcePollModule(ModuleType type)
    {
        Task.Run(() => PollSingleModule(type, includeProcesses: true));
    }

    public double? GetModuleSummaryValue(ModuleType type) => type switch
    {
        ModuleType.Cpu => Cpu.TotalUsage,
        ModuleType.Gpu => Gpu.ActiveGpu?.Utilization,
        ModuleType.Ram => Ram.UsageRatio,
        ModuleType.Disk => Disk.PrimaryDrive?.UsageRatio,
        ModuleType.Battery => Battery.IsPresent ? Battery.Level : null,
        _ => null
    };

    private async Task PollLoopAsync(CancellationToken ct)
    {
        // Initial burst poll so UI populates immediately
        foreach (var desc in ModuleCatalog.All)
        {
            if (ct.IsCancellationRequested) break;
            var cfg = Store.Current.GetModule(desc.Type);
            if (cfg.Enabled || desc.Type is ModuleType.Cpu or ModuleType.Ram)
            {
                PollSingleModule(desc.Type, includeProcesses: false);
            }
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        while (!ct.IsCancellationRequested && await timer.WaitForNextTickAsync(ct))
        {
            if (Store.Current.Paused) continue;
            var tick = Interlocked.Increment(ref _tickCount);

            foreach (var desc in ModuleCatalog.All)
            {
                if (ct.IsCancellationRequested) break;
                var cfg = Store.Current.GetModule(desc.Type);
                var isPopupOpen = ActivePopupModule == desc.Type || ActivePopupModule == ModuleType.Combined;
                if (!cfg.Enabled && !isPopupOpen && !SettingsWindowOpen) continue;

                var interval = Math.Max(1, cfg.UpdateIntervalSeconds);
                if (isPopupOpen && desc.Type != ModuleType.Bluetooth)
                    interval = Math.Min(interval, 2);

                if (tick % interval != 0 && tick > 1) continue;

                PollSingleModule(desc.Type, includeProcesses: isPopupOpen);
            }
        }
    }

    private void PollSingleModule(ModuleType type, bool includeProcesses)
    {
        try
        {
            var cfg = Store.Current.GetModule(type);
            switch (type)
            {
                case ModuleType.Cpu:
                    CpuHistory.Resize(cfg.ChartHistoryPoints);
                    Cpu = _cpuReader.Read(cfg.TopProcessesCount, includeProcesses);
                    CpuHistory.Append(Cpu.TotalUsage, Cpu.Timestamp);
                    CheckThreshold("cpu_high", "CPU", Cpu.TotalUsage, cfg.NotificationEnabled, cfg.NotificationThreshold, false, cfg.NotificationConsecutive,
                        $"CPU usage reached {Cpu.TotalUsage * 100:0}%");
                    break;

                case ModuleType.Gpu:
                    GpuHistory.Resize(cfg.ChartHistoryPoints);
                    GpuMemoryHistory.Resize(cfg.ChartHistoryPoints);
                    Gpu = _gpuReader.Read(cfg.SelectedDeviceId, cfg.TopProcessesCount, includeProcesses);
                    if (Gpu.ActiveGpu is not null)
                    {
                        GpuHistory.Append(Gpu.ActiveGpu.Utilization, Gpu.Timestamp);
                        if (Gpu.ActiveGpu.MemoryUsage is not null)
                            GpuMemoryHistory.Append(Gpu.ActiveGpu.MemoryUsage.Value, Gpu.Timestamp);
                        CheckThreshold("gpu_high", "GPU", Gpu.ActiveGpu.Utilization, cfg.NotificationEnabled, cfg.NotificationThreshold, false, cfg.NotificationConsecutive,
                            $"GPU utilization reached {Gpu.ActiveGpu.Utilization * 100:0}%");
                    }
                    break;

                case ModuleType.Ram:
                    RamHistory.Resize(cfg.ChartHistoryPoints);
                    Ram = _ramReader.Read(cfg.TopProcessesCount, includeProcesses);
                    RamHistory.Append(Ram.UsageRatio, Ram.Timestamp);
                    CheckThreshold("ram_high", "RAM", Ram.UsageRatio, cfg.NotificationEnabled, cfg.NotificationThreshold, false, cfg.NotificationConsecutive,
                        $"Memory usage reached {Ram.UsageRatio * 100:0}%");
                    break;

                case ModuleType.Disk:
                    DiskActivityHistory.Resize(cfg.ChartHistoryPoints);
                    Disk = _diskReader.Read(cfg.SelectedDeviceId, cfg.ShowRemovableDisks, cfg.TopProcessesCount, includeProcesses);
                    DiskActivityHistory.Append(Disk.TotalWriteBytesPerSec, Disk.TotalReadBytesPerSec, Disk.Timestamp);
                    if (Disk.PrimaryDrive is not null)
                    {
                        CheckThreshold("disk_high", "Disk", Disk.PrimaryDrive.UsageRatio, cfg.NotificationEnabled, cfg.NotificationThreshold, false, cfg.NotificationConsecutive,
                            $"Disk {Disk.PrimaryDrive.Id} usage reached {Disk.PrimaryDrive.UsageRatio * 100:0}%");
                    }
                    break;

                case ModuleType.Sensors:
                    Sensors = _sensorsReader.Read();
                    foreach (var s in Sensors.Sensors)
                    {
                        var hist = SensorHistories.GetOrAdd(s.Key, _ => new LineChartData(120));
                        hist.Append(s.Value, Sensors.Timestamp);
                    }
                    var hottestCpu = Sensors.Sensors.FirstOrDefault(s => s.Key == "computed:cpu_hottest");
                    if (hottestCpu is not null)
                    {
                        CheckThreshold("sensor_temp", "Sensors", hottestCpu.Value / 100.0, cfg.NotificationEnabled, cfg.NotificationThreshold, false, cfg.NotificationConsecutive,
                            $"CPU temperature reached {hottestCpu.Value:0}°C");
                    }
                    break;

                case ModuleType.Network:
                    NetworkBandwidthHistory.Resize(cfg.ChartHistoryPoints);
                    Network = _networkReader.Read(
                        cfg.SelectedDeviceId,
                        cfg.ShowPublicIp,
                        cfg.PublicIpRefreshHours,
                        cfg.ConnectivityHost,
                        cfg.ConnectivityIntervalSeconds,
                        cfg.VpnMode,
                        cfg.TopProcessesCount,
                        includeProcesses
                    );
                    NetworkBandwidthHistory.Append(Network.UploadBytesPerSec, Network.DownloadBytesPerSec, Network.Timestamp);
                    break;

                case ModuleType.Battery:
                    Battery = _batteryReader.Read();
                    if (Battery.IsPresent)
                    {
                        BatteryHistory.Append(Battery.Level, Battery.IsCharging, Battery.Timestamp);
                        if (!Battery.IsCharging)
                        {
                            CheckThreshold("bat_low", "Battery", Battery.Level, cfg.NotificationEnabled, cfg.NotificationLowThreshold, true, cfg.NotificationConsecutive,
                                $"Battery low: {Battery.Level * 100:0}%");
                        }
                    }
                    break;

                case ModuleType.Bluetooth:
                    Bluetooth = _bluetoothReader.Read();
                    foreach (var dev in Bluetooth.Devices.Where(d => d.BatteryPercent.HasValue))
                    {
                        CheckThreshold($"bt_{dev.Name}", "Bluetooth", dev.BatteryPercent!.Value / 100.0, cfg.NotificationEnabled, cfg.NotificationLowThreshold, true, 1,
                            $"{dev.Name} battery low: {dev.BatteryPercent}%");
                    }
                    break;

                case ModuleType.Clock:
                    Clock = _clockReader.Read(cfg.Clocks);
                    break;
            }

            ModuleUpdated?.Invoke(type);
        }
        catch
        {
            // Keep telemetry loop resilient
        }
    }

    private void CheckThreshold(string id, string title, double value, bool enabled, double threshold, bool isLessThan, int consecutive, string message)
    {
        if (!enabled || threshold <= 0)
        {
            _breachCounts.Remove(id);
            _notifiedAlerts.Remove(id);
            return;
        }

        var breached = isLessThan ? value <= threshold : value >= threshold;
        if (breached)
        {
            var count = _breachCounts.GetValueOrDefault(id) + 1;
            _breachCounts[id] = count;
            if (count >= Math.Max(1, consecutive) && _notifiedAlerts.Add(id))
            {
                NotificationRaised?.Invoke(title, message);
            }
        }
        else
        {
            _breachCounts[id] = 0;
            _notifiedAlerts.Remove(id);
        }
    }

    public void Dispose()
    {
        Stop();
        StressTest.Dispose();
        _cpuReader.Dispose();
        _diskReader.Dispose();
        _networkReader.Dispose();
        HardwareHost.Dispose();
    }
}
