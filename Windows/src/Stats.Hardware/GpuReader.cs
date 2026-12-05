using System.Diagnostics;
using System.Text.RegularExpressions;
using Stats.Core.Models;

namespace Stats.Hardware;

public sealed partial class GpuReader
{
    private readonly HardwareMonitorHost _host;
    private readonly SystemInfoReader _sysInfo;

    [GeneratedRegex(@"pid_(\d+)_", RegexOptions.Compiled | RegexOptions.IgnoreCase)]
    private static partial Regex PidRegex();

    public GpuReader(HardwareMonitorHost host, SystemInfoReader sysInfo)
    {
        _host = host;
        _sysInfo = sysInfo;
    }

    public GpuSnapshot Read(string selectedGpuId = "auto", int topProcessCount = 8, bool includeProcesses = false)
    {
        var gpus = _host.ReadGpus();

        // Fallback to WMI video controller list if LHM found none
        if (gpus.Count == 0)
        {
            var info = _sysInfo.Read();
            var pdhUtil = ReadAggregateGpuEngineUtilization();
            foreach (var g in info.Gpus)
            {
                if (g.Name.Contains("Microsoft", StringComparison.OrdinalIgnoreCase) && info.Gpus.Count > 1)
                    continue;
                gpus.Add(new GpuDeviceInfo
                {
                    Id = g.Name,
                    Name = g.Name,
                    Vendor = DetectVendor(g.Name),
                    Utilization = pdhUtil,
                    VramTotalBytes = g.VramBytes
                });
            }
        }

        GpuDeviceInfo? active = null;
        if (gpus.Count > 0)
        {
            if (!string.IsNullOrWhiteSpace(selectedGpuId) && !selectedGpuId.Equals("auto", StringComparison.OrdinalIgnoreCase))
            {
                active = gpus.FirstOrDefault(g => g.Id == selectedGpuId || g.Name == selectedGpuId);
            }
            active ??= gpus.OrderByDescending(g => g.Utilization).ThenByDescending(g => g.VramTotalBytes ?? 0).First();
        }

        var procs = includeProcesses && topProcessCount > 0
            ? ReadTopGpuProcesses(topProcessCount)
            : [];

        return new GpuSnapshot
        {
            Timestamp = DateTime.Now,
            Gpus = gpus,
            ActiveGpu = active,
            TopProcesses = procs
        };
    }

    private static double ReadAggregateGpuEngineUtilization()
    {
        try
        {
            var cat = new PerformanceCounterCategory("GPU Engine");
            var data = cat.ReadCategory();
            if (!data.Contains("Utilization Percentage")) return 0;
            var samples = data["Utilization Percentage"];
            double sum = 0;
            foreach (System.Collections.DictionaryEntry entry in samples)
            {
                if (entry.Key is string name && name.Contains("engtype_3D", StringComparison.OrdinalIgnoreCase))
                {
                    var inst = (InstanceData)entry.Value!;
                    sum += inst.RawValue;
                }
            }
            return Math.Clamp(sum / 100.0, 0, 1);
        }
        catch
        {
            return 0;
        }
    }

    private static IReadOnlyList<TopProcess> ReadTopGpuProcesses(int count)
    {
        var perPid = new Dictionary<int, double>();
        try
        {
            var cat = new PerformanceCounterCategory("GPU Engine");
            var instances = cat.GetInstanceNames();
            var counters = new List<(int Pid, PerformanceCounter Counter)>();
            foreach (var inst in instances)
            {
                var m = PidRegex().Match(inst);
                if (!m.Success || !int.TryParse(m.Groups[1].Value, out var pid) || pid <= 4) continue;
                try
                {
                    var pc = new PerformanceCounter("GPU Engine", "Utilization Percentage", inst, true);
                    var v = pc.NextValue();
                    if (v > 0.05)
                    {
                        perPid[pid] = perPid.GetValueOrDefault(pid) + v;
                    }
                    pc.Dispose();
                }
                catch { }
            }
        }
        catch { }

        var list = new List<TopProcess>();
        foreach (var kv in perPid.OrderByDescending(k => k.Value).Take(count))
        {
            var name = $"PID {kv.Key}";
            try
            {
                using var p = Process.GetProcessById(kv.Key);
                name = p.ProcessName;
            }
            catch { }
            var val = Math.Min(100, kv.Value);
            list.Add(new TopProcess(kv.Key, name, val, $"{val:0.0}%"));
        }
        return list;
    }

    private static string DetectVendor(string name)
    {
        if (name.Contains("AMD", StringComparison.OrdinalIgnoreCase) || name.Contains("Radeon", StringComparison.OrdinalIgnoreCase)) return "AMD";
        if (name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) || name.Contains("GeForce", StringComparison.OrdinalIgnoreCase)) return "NVIDIA";
        if (name.Contains("Intel", StringComparison.OrdinalIgnoreCase)) return "Intel";
        return "GPU";
    }
}
