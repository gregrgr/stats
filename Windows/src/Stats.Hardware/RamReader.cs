using System.Diagnostics;
using System.Runtime.InteropServices;
using Stats.Core.Helpers;
using Stats.Core.Models;

namespace Stats.Hardware;

public sealed class RamReader
{
    public RamSnapshot Read(int topProcessCount = 8, bool includeProcesses = true)
    {
        long total = 0, free = 0, used = 0;
        long kernelWired = 0, cached = 0, app = 0;
        long swapTotal = 0, swapUsed = 0;

        var memStatus = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (GlobalMemoryStatusEx(ref memStatus))
        {
            total = (long)memStatus.ullTotalPhys;
            free = (long)memStatus.ullAvailPhys;
            used = Math.Max(0, total - free);

            // Windows PageFile = TotalPageFile (Commit Limit) - TotalPhys
            var pageFileLimit = (long)memStatus.ullTotalPageFile;
            var pageFileAvail = (long)memStatus.ullAvailPageFile;
            var commitUsed = Math.Max(0, pageFileLimit - pageFileAvail);
            swapTotal = Math.Max(0, pageFileLimit - total);
            swapUsed = Math.Max(0, commitUsed - used);
        }

        var perf = new PERFORMANCE_INFORMATION { cb = (uint)Marshal.SizeOf<PERFORMANCE_INFORMATION>() };
        if (GetPerformanceInfo(out perf, perf.cb))
        {
            var pageSize = (long)perf.PageSize;
            kernelWired = (long)perf.KernelTotal * pageSize;
            cached = (long)perf.SystemCache * pageSize;
            app = Math.Max(0, used - kernelWired);
            if (cached > free) cached = Math.Min(cached, used / 3);
        }
        else
        {
            app = used;
        }

        var usageRatio = total > 0 ? Math.Clamp((double)used / total, 0, 1) : 0;
        var pressureLevel = usageRatio >= 0.85
            ? RamPressureLevel.Critical
            : usageRatio >= 0.65
                ? RamPressureLevel.Warning
                : RamPressureLevel.Normal;

        var topProcs = includeProcesses && topProcessCount > 0
            ? ReadTopMemoryProcesses(topProcessCount)
            : [];

        return new RamSnapshot
        {
            Timestamp = DateTime.Now,
            TotalBytes = total,
            UsedBytes = used,
            FreeBytes = free,
            AppBytes = app,
            KernelWiredBytes = kernelWired,
            CachedBytes = cached,
            SwapTotalBytes = swapTotal,
            SwapUsedBytes = swapUsed,
            PressureLevel = pressureLevel,
            PressureRatio = usageRatio,
            TopProcesses = topProcs
        };
    }

    private static IReadOnlyList<TopProcess> ReadTopMemoryProcesses(int count)
    {
        var list = new List<TopProcess>();
        foreach (var proc in Process.GetProcesses())
        {
            try
            {
                var pid = proc.Id;
                if (pid is 0 or 4) continue;
                var ws = proc.WorkingSet64;
                if (ws > 0)
                {
                    list.Add(new TopProcess(pid, proc.ProcessName, ws, Units.FormatBytes(ws, useMemoryBase: true, decimals: 1)));
                }
            }
            catch { }
            finally
            {
                proc.Dispose();
            }
        }
        return list.OrderByDescending(p => p.Value).Take(count).ToList();
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PERFORMANCE_INFORMATION
    {
        public uint cb;
        public nuint CommitTotal;
        public nuint CommitLimit;
        public nuint CommitPeak;
        public nuint PhysicalTotal;
        public nuint PhysicalAvailable;
        public nuint SystemCache;
        public nuint KernelTotal;
        public nuint KernelPaged;
        public nuint KernelNonpaged;
        public nuint PageSize;
        public uint HandleCount;
        public uint ProcessCount;
        public uint ThreadCount;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    [DllImport("psapi.dll", SetLastError = true)]
    private static extern bool GetPerformanceInfo(out PERFORMANCE_INFORMATION pPerformanceInformation, uint cb);
}
