using LibreHardwareMonitor.Hardware;
using Stats.Core.Models;

namespace Stats.Hardware;

public sealed class HardwareMonitorHost : IDisposable
{
    private readonly object _lock = new();
    private Computer? _computer;
    private DateTime _lastUpdate = DateTime.MinValue;
    private bool _disposed;

    public bool IsInitialized { get; private set; }

    public HardwareMonitorHost()
    {
        try
        {
            _computer = new Computer
            {
                IsCpuEnabled = true,
                IsGpuEnabled = true,
                IsMemoryEnabled = true,
                IsMotherboardEnabled = true,
                IsControllerEnabled = true,
                IsStorageEnabled = true,
                IsBatteryEnabled = true,
                IsPsuEnabled = true,
                IsNetworkEnabled = false
            };
            _computer.Open();
            IsInitialized = true;
        }
        catch
        {
            IsInitialized = false;
            _computer = null;
        }
    }

    public void EnsureUpdated(TimeSpan? minInterval = null)
    {
        var interval = minInterval ?? TimeSpan.FromMilliseconds(850);
        lock (_lock)
        {
            if (_disposed || _computer is null) return;
            var now = DateTime.UtcNow;
            if (now - _lastUpdate < interval) return;
            _lastUpdate = now;

            try
            {
                foreach (var hw in _computer.Hardware)
                {
                    UpdateRecursive(hw);
                }
            }
            catch
            {
                // Ignore transient hardware polling errors
            }
        }
    }

    private static void UpdateRecursive(IHardware hardware)
    {
        try
        {
            hardware.Update();
            foreach (var sub in hardware.SubHardware)
                UpdateRecursive(sub);
        }
        catch
        {
            // Ignore per-device read failures
        }
    }

    public (double? TempC, double? PowerW, double? FreqMHz, double[] CoreLoads) ReadCpuSensors()
    {
        EnsureUpdated();
        lock (_lock)
        {
            if (_computer is null) return (null, null, null, []);

            double? temp = null;
            double? power = null;
            var clocks = new List<double>();
            var coreLoads = new SortedDictionary<int, double>();

            foreach (var hw in _computer.Hardware.Where(h => h.HardwareType == HardwareType.Cpu))
            {
                foreach (var s in EnumerateSensors(hw))
                {
                    if (s.Value is null || !float.IsFinite(s.Value.Value)) continue;
                    var val = (double)s.Value.Value;

                    switch (s.SensorType)
                    {
                        case SensorType.Temperature:
                            if (s.Name.Contains("Package", StringComparison.OrdinalIgnoreCase) ||
                                s.Name.Contains("Tctl", StringComparison.OrdinalIgnoreCase) ||
                                s.Name.Contains("Tdie", StringComparison.OrdinalIgnoreCase) ||
                                s.Name.Contains("Average", StringComparison.OrdinalIgnoreCase))
                            {
                                temp = val;
                            }
                            else if (temp is null && val > 5 && val < 130)
                            {
                                temp = val;
                            }
                            break;

                        case SensorType.Power:
                            if (s.Name.Contains("Package", StringComparison.OrdinalIgnoreCase) ||
                                s.Name.Contains("Total", StringComparison.OrdinalIgnoreCase) ||
                                power is null)
                            {
                                power = val;
                            }
                            break;

                        case SensorType.Clock:
                            if (val > 200 && val < 6800 && !s.Name.Contains("Bus", StringComparison.OrdinalIgnoreCase))
                                clocks.Add(val);
                            break;

                        case SensorType.Load:
                            if (s.Name.Contains("Core #", StringComparison.OrdinalIgnoreCase) &&
                                !s.Name.Contains("Total", StringComparison.OrdinalIgnoreCase))
                            {
                                coreLoads[coreLoads.Count] = Math.Clamp(val / 100.0, 0, 1);
                            }
                            break;
                    }
                }
            }

            double? avgClock = clocks.Count > 0 ? clocks.Average() : null;
            return (temp, power, avgClock, coreLoads.Values.ToArray());
        }
    }

    public List<GpuDeviceInfo> ReadGpus()
    {
        EnsureUpdated();
        lock (_lock)
        {
            var result = new List<GpuDeviceInfo>();
            if (_computer is null) return result;

            foreach (var hw in _computer.Hardware.Where(h =>
                         h.HardwareType is HardwareType.GpuAmd or HardwareType.GpuNvidia or HardwareType.GpuIntel))
            {
                double util = 0;
                double? temp = null;
                double? coreClock = null;
                double? memClock = null;
                double? fanRpm = null;
                double? fanPct = null;
                double? power = null;
                double? vramUsedMb = null;
                double? vramTotalMb = null;
                double? memLoadPct = null;

                foreach (var s in EnumerateSensors(hw))
                {
                    if (s.Value is null || !float.IsFinite(s.Value.Value)) continue;
                    var val = (double)s.Value.Value;

                    switch (s.SensorType)
                    {
                        case SensorType.Load:
                            if (s.Name.Contains("Core", StringComparison.OrdinalIgnoreCase) ||
                                s.Name.Contains("3D", StringComparison.OrdinalIgnoreCase))
                                util = Math.Clamp(val / 100.0, 0, 1);
                            else if (s.Name.Contains("Memory", StringComparison.OrdinalIgnoreCase))
                                memLoadPct = Math.Clamp(val / 100.0, 0, 1);
                            break;
                        case SensorType.Temperature:
                            if (s.Name.Contains("Core", StringComparison.OrdinalIgnoreCase) ||
                                s.Name.Contains("VR", StringComparison.OrdinalIgnoreCase) == false)
                            {
                                if (temp is null || s.Name.Contains("Core", StringComparison.OrdinalIgnoreCase))
                                    temp = val;
                            }
                            break;
                        case SensorType.Clock:
                            if (s.Name.Contains("Core", StringComparison.OrdinalIgnoreCase))
                                coreClock = val;
                            else if (s.Name.Contains("Memory", StringComparison.OrdinalIgnoreCase))
                                memClock = val;
                            break;
                        case SensorType.Fan:
                            fanRpm = val;
                            break;
                        case SensorType.Control:
                            if (s.Name.Contains("Fan", StringComparison.OrdinalIgnoreCase))
                                fanPct = Math.Clamp(val / 100.0, 0, 1);
                            break;
                        case SensorType.Power:
                            if (power is null || s.Name.Contains("Package", StringComparison.OrdinalIgnoreCase) ||
                                s.Name.Contains("Core", StringComparison.OrdinalIgnoreCase) ||
                                s.Name.Contains("Total", StringComparison.OrdinalIgnoreCase))
                                power = val;
                            break;
                        case SensorType.SmallData:
                            if (s.Name.Contains("Memory Used", StringComparison.OrdinalIgnoreCase) ||
                                s.Name.Contains("D3D Dedicated Memory Used", StringComparison.OrdinalIgnoreCase))
                                vramUsedMb = val;
                            else if (s.Name.Contains("Memory Total", StringComparison.OrdinalIgnoreCase))
                                vramTotalMb = val;
                            break;
                    }
                }

                long? usedBytes = vramUsedMb is not null ? (long)(vramUsedMb.Value * 1024 * 1024) : null;
                long? totalBytes = vramTotalMb is not null ? (long)(vramTotalMb.Value * 1024 * 1024) : null;
                double? memRatio = memLoadPct ?? (usedBytes is not null && totalBytes > 0
                    ? Math.Clamp((double)usedBytes.Value / totalBytes.Value, 0, 1)
                    : null);

                var vendor = hw.HardwareType switch
                {
                    HardwareType.GpuAmd => "AMD",
                    HardwareType.GpuNvidia => "NVIDIA",
                    HardwareType.GpuIntel => "Intel",
                    _ => "GPU"
                };

                result.Add(new GpuDeviceInfo
                {
                    Id = hw.Identifier.ToString(),
                    Name = hw.Name,
                    Vendor = vendor,
                    Utilization = util,
                    MemoryUsage = memRatio,
                    VramUsedBytes = usedBytes,
                    VramTotalBytes = totalBytes,
                    TemperatureC = temp,
                    CoreClockMHz = coreClock,
                    MemoryClockMHz = memClock,
                    FanRpm = fanRpm,
                    FanPercent = fanPct,
                    PowerWatts = power
                });
            }

            return result;
        }
    }

    public List<(string Name, double? TempC, double? RemainingLifePct, long? TotalWrittenBytes, long? TotalReadBytes, int? PowerOnHours)> ReadStorageSmart()
    {
        EnsureUpdated();
        lock (_lock)
        {
            var result = new List<(string, double?, double?, long?, long?, int?)>();
            if (_computer is null) return result;

            foreach (var hw in _computer.Hardware.Where(h => h.HardwareType == HardwareType.Storage))
            {
                double? temp = null;
                double? life = null;
                long? written = null;
                long? read = null;
                int? hours = null;

                foreach (var s in EnumerateSensors(hw))
                {
                    if (s.Value is null || !float.IsFinite(s.Value.Value)) continue;
                    var val = (double)s.Value.Value;

                    if (s.SensorType == SensorType.Temperature && temp is null)
                        temp = val;
                    else if (s.SensorType == SensorType.Level &&
                             (s.Name.Contains("Life", StringComparison.OrdinalIgnoreCase) ||
                              s.Name.Contains("Spare", StringComparison.OrdinalIgnoreCase)))
                        life = val;
                    else if (s.SensorType == SensorType.Data &&
                             s.Name.Contains("Written", StringComparison.OrdinalIgnoreCase))
                        written = (long)(val * 1024 * 1024 * 1024);
                    else if (s.SensorType == SensorType.Data &&
                             s.Name.Contains("Read", StringComparison.OrdinalIgnoreCase))
                        read = (long)(val * 1024 * 1024 * 1024);
                    else if (s.Name.Contains("Power On Hours", StringComparison.OrdinalIgnoreCase) ||
                             s.Name.Contains("Hours", StringComparison.OrdinalIgnoreCase))
                        hours = (int)val;
                }

                result.Add((hw.Name, temp, life, written, read, hours));
            }
            return result;
        }
    }

    public (List<SensorReading> Sensors, List<SensorReading> Fans) ReadAllSensors()
    {
        EnsureUpdated();
        lock (_lock)
        {
            var sensors = new List<SensorReading>();
            var fans = new List<SensorReading>();
            if (_computer is null) return (sensors, fans);

            var cpuTemps = new List<double>();
            var gpuTemps = new List<double>();
            double maxFanRpm = 0;

            foreach (var hw in _computer.Hardware)
            {
                var group = hw.HardwareType switch
                {
                    HardwareType.Cpu => "CPU",
                    HardwareType.GpuAmd or HardwareType.GpuNvidia or HardwareType.GpuIntel => "GPU",
                    HardwareType.Motherboard or HardwareType.SuperIO => "Motherboard",
                    HardwareType.Storage => "Storage",
                    HardwareType.Memory => "Memory",
                    HardwareType.Battery => "Battery",
                    HardwareType.Psu => "PSU",
                    HardwareType.Cooler or HardwareType.EmbeddedController => "Cooler",
                    _ => "System"
                };

                var fanControls = EnumerateSensors(hw)
                    .Where(s => s.SensorType == SensorType.Control && s.Value is not null)
                    .ToDictionary(s => s.Name, s => (double)s.Value!.Value, StringComparer.OrdinalIgnoreCase);

                foreach (var s in EnumerateSensors(hw))
                {
                    if (s.Value is null || !float.IsFinite(s.Value.Value)) continue;
                    var val = (double)s.Value.Value;
                    var key = s.Identifier.ToString();
                    var displayName = $"{hw.Name}: {s.Name}";
                    if (hw.Name.Length > 22)
                        displayName = $"{group} · {s.Name}";

                    switch (s.SensorType)
                    {
                        case SensorType.Temperature:
                            if (val <= 0 || val > 150) continue;
                            if (group == "CPU") cpuTemps.Add(val);
                            if (group == "GPU") gpuTemps.Add(val);
                            sensors.Add(new SensorReading
                            {
                                Key = key,
                                Name = displayName,
                                Group = group,
                                Category = SensorCategory.Temperature,
                                Value = val,
                                MinValue = s.Min,
                                MaxValue = s.Max,
                                Unit = "°C"
                            });
                            break;

                        case SensorType.Voltage:
                            if (val <= 0) continue;
                            sensors.Add(new SensorReading
                            {
                                Key = key,
                                Name = displayName,
                                Group = group,
                                Category = SensorCategory.Voltage,
                                Value = val,
                                MinValue = s.Min,
                                MaxValue = s.Max,
                                Unit = "V"
                            });
                            break;

                        case SensorType.Power:
                            if (val < 0) continue;
                            sensors.Add(new SensorReading
                            {
                                Key = key,
                                Name = displayName,
                                Group = group,
                                Category = SensorCategory.Power,
                                Value = val,
                                MinValue = s.Min,
                                MaxValue = s.Max,
                                Unit = "W"
                            });
                            break;

                        case SensorType.Current:
                            if (val < 0) continue;
                            sensors.Add(new SensorReading
                            {
                                Key = key,
                                Name = displayName,
                                Group = group,
                                Category = SensorCategory.Current,
                                Value = val,
                                MinValue = s.Min,
                                MaxValue = s.Max,
                                Unit = "A"
                            });
                            break;

                        case SensorType.Clock:
                            if (val <= 0) continue;
                            sensors.Add(new SensorReading
                            {
                                Key = key,
                                Name = displayName,
                                Group = group,
                                Category = SensorCategory.Clock,
                                Value = val,
                                MinValue = s.Min,
                                MaxValue = s.Max,
                                Unit = "MHz"
                            });
                            break;

                        case SensorType.Fan:
                            if (val < 0) continue;
                            maxFanRpm = Math.Max(maxFanRpm, val);
                            double? pct = val <= 1
                                ? 0.0
                                : fanControls.TryGetValue(s.Name, out var cVal)
                                    ? Math.Clamp(cVal / 100.0, 0, 1)
                                    : Math.Clamp(val / 3000.0, 0, 1);
                            fans.Add(new SensorReading
                            {
                                Key = key,
                                Name = displayName,
                                Group = group,
                                Category = SensorCategory.Fan,
                                Value = val,
                                MinValue = s.Min,
                                MaxValue = s.Max,
                                NormalizedPercent = pct,
                                Unit = "RPM"
                            });
                            break;
                    }
                }
            }

            // Computed aggregate sensors (matching macOS Stats Sensors module)
            if (cpuTemps.Count > 0)
            {
                sensors.Insert(0, new SensorReading
                {
                    Key = "computed:cpu_hottest",
                    Name = "Hottest CPU",
                    Group = "CPU",
                    Category = SensorCategory.Temperature,
                    Value = cpuTemps.Max(),
                    Unit = "°C"
                });
                sensors.Insert(0, new SensorReading
                {
                    Key = "computed:cpu_average",
                    Name = "Average CPU",
                    Group = "CPU",
                    Category = SensorCategory.Temperature,
                    Value = cpuTemps.Average(),
                    Unit = "°C"
                });
            }
            if (gpuTemps.Count > 0)
            {
                sensors.Insert(0, new SensorReading
                {
                    Key = "computed:gpu_hottest",
                    Name = "Hottest GPU",
                    Group = "GPU",
                    Category = SensorCategory.Temperature,
                    Value = gpuTemps.Max(),
                    Unit = "°C"
                });
            }
            if (maxFanRpm > 0)
            {
                fans.Insert(0, new SensorReading
                {
                    Key = "computed:fastest_fan",
                    Name = "Fastest fan",
                    Group = "System",
                    Category = SensorCategory.Fan,
                    Value = maxFanRpm,
                    NormalizedPercent = Math.Clamp(maxFanRpm / 3000.0, 0, 1),
                    Unit = "RPM"
                });
            }

            return (sensors, fans);
        }
    }

    public (double? VoltageV, double? CurrentA, double? PowerW, double? DesignMWh, double? FullMWh, double? TempC) ReadBatterySensors()
    {
        EnsureUpdated();
        lock (_lock)
        {
            if (_computer is null) return (null, null, null, null, null, null);
            double? voltage = null, current = null, power = null, design = null, full = null, temp = null;

            foreach (var hw in _computer.Hardware.Where(h => h.HardwareType == HardwareType.Battery))
            {
                foreach (var s in EnumerateSensors(hw))
                {
                    if (s.Value is null || !float.IsFinite(s.Value.Value)) continue;
                    var val = (double)s.Value.Value;
                    if (s.SensorType == SensorType.Voltage) voltage = val;
                    else if (s.SensorType == SensorType.Current) current = val;
                    else if (s.SensorType == SensorType.Power) power = val;
                    else if (s.SensorType == SensorType.Temperature) temp = val;
                    else if (s.SensorType == SensorType.Energy)
                    {
                        if (s.Name.Contains("Designed", StringComparison.OrdinalIgnoreCase)) design = val;
                        else if (s.Name.Contains("Fully", StringComparison.OrdinalIgnoreCase)) full = val;
                    }
                }
            }
            return (voltage, current, power, design, full, temp);
        }
    }

    private static IEnumerable<ISensor> EnumerateSensors(IHardware hw)
    {
        foreach (var s in hw.Sensors) yield return s;
        foreach (var sub in hw.SubHardware)
        {
            foreach (var s in EnumerateSensors(sub)) yield return s;
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _disposed = true;
            try { _computer?.Close(); } catch { }
            _computer = null;
        }
    }
}
