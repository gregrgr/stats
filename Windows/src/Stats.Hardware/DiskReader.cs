using System.Diagnostics;
using System.Runtime.InteropServices;
using Stats.Core.Helpers;
using Stats.Core.Models;

namespace Stats.Hardware;

public sealed class DiskReader : IDisposable
{
    private readonly HardwareMonitorHost _host;
    private readonly Dictionary<string, (PerformanceCounter Read, PerformanceCounter Write)> _driveCounters = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<int, (ulong ReadBytes, ulong WriteBytes, DateTime Timestamp)> _procIoSamples = [];
    private DateTime _lastCounterRefresh = DateTime.MinValue;

    public DiskReader(HardwareMonitorHost host)
    {
        _host = host;
        RefreshCounters();
    }

    private void RefreshCounters()
    {
        if (DateTime.UtcNow - _lastCounterRefresh < TimeSpan.FromSeconds(15)) return;
        _lastCounterRefresh = DateTime.UtcNow;

        try
        {
            var cat = new PerformanceCounterCategory("LogicalDisk");
            var instances = cat.GetInstanceNames()
                .Where(n => n.Length == 2 && n[1] == ':')
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var key in _driveCounters.Keys.Where(k => !instances.Contains(k)).ToList())
            {
                try { _driveCounters[key].Read.Dispose(); } catch { }
                try { _driveCounters[key].Write.Dispose(); } catch { }
                _driveCounters.Remove(key);
            }

            foreach (var inst in instances)
            {
                if (_driveCounters.ContainsKey(inst)) continue;
                try
                {
                    var r = new PerformanceCounter("LogicalDisk", "Disk Read Bytes/sec", inst, true);
                    var w = new PerformanceCounter("LogicalDisk", "Disk Write Bytes/sec", inst, true);
                    _ = r.NextValue();
                    _ = w.NextValue();
                    _driveCounters[inst] = (r, w);
                }
                catch { }
            }
        }
        catch { }
    }

    public DiskSnapshot Read(string selectedDriveId = "auto", bool showRemovable = true, int topProcessCount = 5, bool includeProcesses = false)
    {
        RefreshCounters();
        var smartList = _host.ReadStorageSmart();
        var drives = new List<DiskDriveInfo>();
        long totalRead = 0, totalWrite = 0;

        int smartIdx = 0;
        foreach (var d in DriveInfo.GetDrives())
        {
            try
            {
                if (!d.IsReady) continue;
                if (d.DriveType != DriveType.Fixed && !(showRemovable && d.DriveType == DriveType.Removable))
                    continue;

                var letter = d.Name.TrimEnd('\\');
                long rBps = 0, wBps = 0;
                if (_driveCounters.TryGetValue(letter, out var counters))
                {
                    try { rBps = Math.Max(0, (long)counters.Read.NextValue()); } catch { }
                    try { wBps = Math.Max(0, (long)counters.Write.NextValue()); } catch { }
                }

                totalRead += rBps;
                totalWrite += wBps;

                var label = string.IsNullOrWhiteSpace(d.VolumeLabel) ? $"Local Disk ({letter})" : $"{d.VolumeLabel} ({letter})";

                // Associate available SMART metrics to fixed drives
                double? temp = null, life = null;
                long? smartWritten = null, smartRead = null;
                int? hours = null;
                string model = "";
                if (d.DriveType == DriveType.Fixed && smartList.Count > 0)
                {
                    var smart = smartList[Math.Min(smartIdx, smartList.Count - 1)];
                    model = smart.Name;
                    temp = smart.TempC;
                    life = smart.RemainingLifePct;
                    smartWritten = smart.TotalWrittenBytes;
                    smartRead = smart.TotalReadBytes;
                    hours = smart.PowerOnHours;
                    smartIdx++;
                }

                drives.Add(new DiskDriveInfo
                {
                    Id = letter,
                    Name = label,
                    MountPoint = d.Name,
                    Model = model,
                    FileSystem = d.DriveFormat,
                    IsRemovable = d.DriveType == DriveType.Removable,
                    TotalBytes = d.TotalSize,
                    FreeBytes = d.AvailableFreeSpace,
                    ReadBytesPerSec = rBps,
                    WriteBytesPerSec = wBps,
                    SmartTemperatureC = temp,
                    SmartRemainingLifePct = life,
                    SmartTotalWrittenBytes = smartWritten,
                    SmartTotalReadBytes = smartRead,
                    SmartPowerOnHours = hours
                });
            }
            catch { }
        }

        DiskDriveInfo? primary = null;
        if (drives.Count > 0)
        {
            if (!string.IsNullOrWhiteSpace(selectedDriveId) && !selectedDriveId.Equals("auto", StringComparison.OrdinalIgnoreCase))
            {
                primary = drives.FirstOrDefault(x => x.Id.Equals(selectedDriveId, StringComparison.OrdinalIgnoreCase));
            }
            primary ??= drives.FirstOrDefault(x => x.Id.Equals("C:", StringComparison.OrdinalIgnoreCase)) ?? drives[0];
        }

        var topProcs = includeProcesses && topProcessCount > 0
            ? ReadTopDiskProcesses(topProcessCount)
            : [];

        return new DiskSnapshot
        {
            Timestamp = DateTime.Now,
            Drives = drives,
            PrimaryDrive = primary,
            TotalReadBytesPerSec = totalRead,
            TotalWriteBytesPerSec = totalWrite,
            TopProcesses = topProcs
        };
    }

    private IReadOnlyList<TopProcess> ReadTopDiskProcesses(int count)
    {
        var now = DateTime.UtcNow;
        var results = new List<TopProcess>();
        var alive = new HashSet<int>();

        foreach (var proc in Process.GetProcesses())
        {
            try
            {
                var pid = proc.Id;
                if (pid is 0 or 4) continue;
                alive.Add(pid);

                if (GetProcessIoCounters(proc.Handle, out var io))
                {
                    if (_procIoSamples.TryGetValue(pid, out var prev))
                    {
                        var dt = (now - prev.Timestamp).TotalSeconds;
                        if (dt > 0.2)
                        {
                            var dRead = io.ReadTransferCount >= prev.ReadBytes ? io.ReadTransferCount - prev.ReadBytes : 0;
                            var dWrite = io.WriteTransferCount >= prev.WriteBytes ? io.WriteTransferCount - prev.WriteBytes : 0;
                            var bps = (double)(dRead + dWrite) / dt;
                            if (bps >= 1024)
                            {
                                results.Add(new TopProcess(
                                    pid,
                                    proc.ProcessName,
                                    bps,
                                    Units.FormatSpeed((long)bps)
                                ));
                            }
                        }
                    }
                    _procIoSamples[pid] = (io.ReadTransferCount, io.WriteTransferCount, now);
                }
            }
            catch { }
            finally
            {
                proc.Dispose();
            }
        }

        foreach (var dead in _procIoSamples.Keys.Where(k => !alive.Contains(k)).ToList())
            _procIoSamples.Remove(dead);

        return results.OrderByDescending(p => p.Value).Take(count).ToList();
    }

    public void Dispose()
    {
        foreach (var kv in _driveCounters.Values)
        {
            try { kv.Read.Dispose(); } catch { }
            try { kv.Write.Dispose(); } catch { }
        }
        _driveCounters.Clear();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IO_COUNTERS
    {
        public ulong ReadOperationCount;
        public ulong WriteOperationCount;
        public ulong OtherOperationCount;
        public ulong ReadTransferCount;
        public ulong WriteTransferCount;
        public ulong OtherTransferCount;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetProcessIoCounters(IntPtr hProcess, out IO_COUNTERS lpIoCounters);
}
