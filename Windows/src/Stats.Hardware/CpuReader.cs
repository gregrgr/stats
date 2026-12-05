using System.Diagnostics;
using System.Runtime.InteropServices;
using Stats.Core.Models;

namespace Stats.Hardware;

public sealed class CpuReader : IDisposable
{
    private readonly HardwareMonitorHost _host;
    private readonly List<PerformanceCounter> _coreCounters = [];
    private ulong _prevIdle, _prevKernel, _prevUser;
    private bool _hasBaseline;

    private double _ema1, _ema5, _ema15;
    private DateTime _lastSampleTime = DateTime.UtcNow;

    private readonly Dictionary<int, (TimeSpan CpuTime, DateTime Timestamp)> _procSamples = [];

    public CpuReader(HardwareMonitorHost host)
    {
        _host = host;
        InitSystemTimesBaseline();
        InitCoreCounters();
    }

    private void InitSystemTimesBaseline()
    {
        if (GetSystemTimes(out var idle, out var kernel, out var user))
        {
            _prevIdle = idle.ToUInt64();
            _prevKernel = kernel.ToUInt64();
            _prevUser = user.ToUInt64();
            _hasBaseline = true;
        }
    }

    private void InitCoreCounters()
    {
        try
        {
            var cat = new PerformanceCounterCategory("Processor Information");
            var instances = cat.GetInstanceNames()
                .Where(n => !n.Contains("_Total", StringComparison.OrdinalIgnoreCase) && n.Contains(','))
                .OrderBy(n =>
                {
                    var parts = n.Split(',');
                    return parts.Length == 2 && int.TryParse(parts[0], out var g) && int.TryParse(parts[1], out var c)
                        ? g * 1000 + c
                        : 99999;
                })
                .ToList();

            foreach (var inst in instances)
            {
                var pc = new PerformanceCounter("Processor Information", "% Processor Time", inst, true);
                _ = pc.NextValue(); // prime
                _coreCounters.Add(pc);
            }
        }
        catch
        {
            // Fallback to LHM core loads
        }
    }

    public CpuSnapshot Read(int topProcessCount = 8, bool includeProcesses = true)
    {
        var now = DateTime.UtcNow;
        var dt = Math.Max(0.2, (now - _lastSampleTime).TotalSeconds);
        _lastSampleTime = now;

        double total = 0, user = 0, sys = 0, idle = 1.0;

        if (GetSystemTimes(out var idleFt, out var kernelFt, out var userFt))
        {
            var curIdle = idleFt.ToUInt64();
            var curKernel = kernelFt.ToUInt64();
            var curUser = userFt.ToUInt64();

            if (_hasBaseline)
            {
                var dIdle = curIdle - _prevIdle;
                var dKernel = curKernel - _prevKernel; // kernel includes idle
                var dUser = curUser - _prevUser;
                var dSys = dKernel >= dIdle ? dKernel - dIdle : 0;
                var dTotal = dKernel + dUser;

                if (dTotal > 0)
                {
                    user = Math.Clamp((double)dUser / dTotal, 0, 1);
                    sys = Math.Clamp((double)dSys / dTotal, 0, 1);
                    idle = Math.Clamp((double)dIdle / dTotal, 0, 1);
                    total = Math.Clamp(user + sys, 0, 1);
                }
            }

            _prevIdle = curIdle;
            _prevKernel = curKernel;
            _prevUser = curUser;
            _hasBaseline = true;
        }

        var (tempC, powerW, freqMHz, lhmCores) = _host.ReadCpuSensors();

        double[] perCore;
        if (_coreCounters.Count > 0)
        {
            perCore = new double[_coreCounters.Count];
            for (var i = 0; i < _coreCounters.Count; i++)
            {
                try { perCore[i] = Math.Clamp(_coreCounters[i].NextValue() / 100.0, 0, 1); }
                catch { perCore[i] = total; }
            }
        }
        else if (lhmCores.Length > 0)
        {
            perCore = lhmCores;
        }
        else
        {
            perCore = Enumerable.Repeat(total, Math.Min(Environment.ProcessorCount, 32)).ToArray();
        }

        // Exponential moving averages (Unix-style 1m, 5m, 15m load equivalent)
        var instantLoad = total * Environment.ProcessorCount;
        if (_ema1 == 0 && _ema5 == 0 && _ema15 == 0)
        {
            _ema1 = _ema5 = _ema15 = instantLoad;
        }
        else
        {
            _ema1 = UpdateEma(_ema1, instantLoad, dt, 60.0);
            _ema5 = UpdateEma(_ema5, instantLoad, dt, 300.0);
            _ema15 = UpdateEma(_ema15, instantLoad, dt, 900.0);
        }

        var topProcs = includeProcesses && topProcessCount > 0
            ? ReadTopCpuProcesses(topProcessCount)
            : [];

        return new CpuSnapshot
        {
            Timestamp = DateTime.Now,
            TotalUsage = total,
            UserUsage = user,
            SystemUsage = sys,
            IdleUsage = idle,
            UsagePerCore = perCore,
            TemperatureC = tempC,
            FrequencyMHz = freqMHz,
            PowerWatts = powerW,
            Load1 = Math.Round(_ema1, 2),
            Load5 = Math.Round(_ema5, 2),
            Load15 = Math.Round(_ema15, 2),
            Uptime = TimeSpan.FromMilliseconds(Environment.TickCount64),
            TopProcesses = topProcs
        };
    }

    private IReadOnlyList<TopProcess> ReadTopCpuProcesses(int count)
    {
        var now = DateTime.UtcNow;
        var results = new List<TopProcess>();
        var alivePids = new HashSet<int>();
        var procCount = Math.Max(1, Environment.ProcessorCount);

        foreach (var proc in Process.GetProcesses())
        {
            try
            {
                var pid = proc.Id;
                if (pid is 0 or 4) continue;
                alivePids.Add(pid);

                var cpuTime = proc.TotalProcessorTime;
                if (_procSamples.TryGetValue(pid, out var prev))
                {
                    var wallMs = (now - prev.Timestamp).TotalMilliseconds;
                    if (wallMs > 100)
                    {
                        var cpuMs = (cpuTime - prev.CpuTime).TotalMilliseconds;
                        var pct = Math.Clamp(cpuMs / (wallMs * procCount) * 100.0, 0, 100.0 * procCount);
                        if (pct >= 0.05)
                        {
                            results.Add(new TopProcess(pid, proc.ProcessName, pct, $"{pct:0.0}%"));
                        }
                    }
                }
                _procSamples[pid] = (cpuTime, now);
            }
            catch
            {
                // System/protected processes
            }
            finally
            {
                proc.Dispose();
            }
        }

        // Cleanup exited PIDs
        foreach (var dead in _procSamples.Keys.Where(k => !alivePids.Contains(k)).ToList())
            _procSamples.Remove(dead);

        return results.OrderByDescending(p => p.Value).Take(count).ToList();
    }

    public static bool TryKillProcess(int pid)
    {
        try
        {
            using var proc = Process.GetProcessById(pid);
            proc.Kill(entireProcessTree: false);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static double UpdateEma(double current, double sample, double dt, double periodSec)
    {
        var alpha = 1.0 - Math.Exp(-dt / periodSec);
        return current + alpha * (sample - current);
    }

    public void Dispose()
    {
        foreach (var pc in _coreCounters)
        {
            try { pc.Dispose(); } catch { }
        }
        _coreCounters.Clear();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FILETIME
    {
        public uint dwLowDateTime;
        public uint dwHighDateTime;
        public ulong ToUInt64() => ((ulong)dwHighDateTime << 32) | dwLowDateTime;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out FILETIME lpIdleTime, out FILETIME lpKernelTime, out FILETIME lpUserTime);
}
