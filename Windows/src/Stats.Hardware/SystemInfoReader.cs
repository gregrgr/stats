using System.Management;
using System.Runtime.InteropServices;
using Stats.Core.Models;

namespace Stats.Hardware;

public sealed class SystemInfoReader
{
    private SystemHardwareInfo? _cached;

    public SystemHardwareInfo Read(bool forceRefresh = false)
    {
        if (_cached is not null && !forceRefresh)
            return _cached;

        string manufacturer = "", model = "", osCaption = "", osVersion = "", osBuild = "";
        string cpuName = "", motherboard = "", serial = "";
        int physicalCores = Environment.ProcessorCount;
        int logicalCores = Environment.ProcessorCount;
        DateTime bootTime = DateTime.Now - TimeSpan.FromMilliseconds(Environment.TickCount64);

        var dimms = new List<MemoryDimmInfo>();
        var gpus = new List<GpuHardwareInfo>();
        var disks = new List<DiskHardwareInfo>();

        try
        {
            using var cs = new ManagementObjectSearcher("SELECT Manufacturer, Model FROM Win32_ComputerSystem");
            foreach (var obj in cs.Get())
            {
                manufacturer = obj["Manufacturer"]?.ToString()?.Trim() ?? "";
                model = obj["Model"]?.ToString()?.Trim() ?? "";
            }
        }
        catch { }

        try
        {
            using var os = new ManagementObjectSearcher("SELECT Caption, Version, BuildNumber, LastBootUpTime FROM Win32_OperatingSystem");
            foreach (var obj in os.Get())
            {
                osCaption = obj["Caption"]?.ToString()?.Trim() ?? "Windows";
                osVersion = obj["Version"]?.ToString()?.Trim() ?? "";
                osBuild = obj["BuildNumber"]?.ToString()?.Trim() ?? "";
                if (obj["LastBootUpTime"] is string raw && raw.Length >= 14)
                {
                    try { bootTime = ManagementDateTimeConverter.ToDateTime(raw); } catch { }
                }
            }
        }
        catch { }

        try
        {
            using var cpu = new ManagementObjectSearcher("SELECT Name, NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor");
            foreach (var obj in cpu.Get())
            {
                cpuName = obj["Name"]?.ToString()?.Trim() ?? "";
                if (obj["NumberOfCores"] is not null) physicalCores = Convert.ToInt32(obj["NumberOfCores"]);
                if (obj["NumberOfLogicalProcessors"] is not null) logicalCores = Convert.ToInt32(obj["NumberOfLogicalProcessors"]);
                break;
            }
        }
        catch { }

        try
        {
            using var mem = new ManagementObjectSearcher("SELECT Capacity, Speed, ConfiguredClockSpeed, SMBIOSMemoryType, DeviceLocator, BankLabel FROM Win32_PhysicalMemory");
            foreach (var obj in mem.Get())
            {
                var capBytes = obj["Capacity"] is not null ? Convert.ToInt64(obj["Capacity"]) : 0;
                var capGb = capBytes > 0 ? $"{Math.Round(capBytes / (1024.0 * 1024 * 1024)):0} GB" : "Unknown";
                var speedVal = obj["ConfiguredClockSpeed"] ?? obj["Speed"];
                var speed = speedVal is not null ? $"{speedVal} MHz" : "";
                var memTypeCode = obj["SMBIOSMemoryType"] is not null ? Convert.ToInt32(obj["SMBIOSMemoryType"]) : 0;
                var memType = memTypeCode switch
                {
                    20 => "DDR",
                    21 => "DDR2",
                    24 => "DDR3",
                    26 => "DDR4",
                    30 => "LPDDR4",
                    34 => "DDR5",
                    35 => "LPDDR5",
                    _ => "RAM"
                };
                var slot = obj["DeviceLocator"]?.ToString()?.Trim() ?? "";
                var bank = obj["BankLabel"]?.ToString()?.Trim() ?? "";
                dimms.Add(new MemoryDimmInfo(capGb, speed, memType, slot, bank));
            }
        }
        catch { }

        try
        {
            var regVram = ReadRegistryGpuVramMap();
            using var gpu = new ManagementObjectSearcher("SELECT Name, AdapterRAM FROM Win32_VideoController");
            foreach (var obj in gpu.Get())
            {
                var name = obj["Name"]?.ToString()?.Trim() ?? "";
                if (string.IsNullOrWhiteSpace(name)) continue;
                long? vram = null;
                if (regVram.TryGetValue(name, out var v64) && v64 > 0)
                {
                    vram = v64;
                }
                else if (obj["AdapterRAM"] is not null)
                {
                    var v32 = Convert.ToInt64(obj["AdapterRAM"]);
                    if (v32 > 0 && v32 < 4290000000L) vram = v32;
                }
                gpus.Add(new GpuHardwareInfo(name, vram));
            }
        }
        catch { }

        try
        {
            using var dsk = new ManagementObjectSearcher("SELECT Model, Size FROM Win32_DiskDrive");
            foreach (var obj in dsk.Get())
            {
                var name = obj["Model"]?.ToString()?.Trim() ?? "Disk";
                var size = obj["Size"] is not null ? Convert.ToInt64(obj["Size"]) : 0;
                disks.Add(new DiskHardwareInfo(name, size));
            }
        }
        catch { }

        try
        {
            using var bb = new ManagementObjectSearcher("SELECT Manufacturer, Product FROM Win32_BaseBoard");
            foreach (var obj in bb.Get())
            {
                var m = obj["Manufacturer"]?.ToString()?.Trim() ?? "";
                var p = obj["Product"]?.ToString()?.Trim() ?? "";
                motherboard = $"{m} {p}".Trim();
                break;
            }
        }
        catch { }

        try
        {
            using var bios = new ManagementObjectSearcher("SELECT SerialNumber FROM Win32_BIOS");
            foreach (var obj in bios.Get())
            {
                serial = obj["SerialNumber"]?.ToString()?.Trim() ?? "";
                break;
            }
        }
        catch { }

        var displays = ReadDisplays();

        _cached = new SystemHardwareInfo
        {
            MachineName = Environment.MachineName,
            Manufacturer = manufacturer,
            Model = model,
            OsCaption = osCaption,
            OsVersion = osVersion,
            OsBuild = osBuild,
            CpuName = cpuName,
            PhysicalCores = physicalCores,
            LogicalCores = logicalCores,
            MemoryDimms = dimms,
            Gpus = gpus,
            Disks = disks,
            Displays = displays,
            Motherboard = motherboard,
            SerialNumber = serial,
            BootTime = bootTime
        };

        return _cached;
    }

    private static Dictionary<string, long> ReadRegistryGpuVramMap()
    {
        var map = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var root = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\ControlSet001\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            if (root is null) return map;
            foreach (var subName in root.GetSubKeyNames())
            {
                if (!subName.StartsWith('0')) continue;
                try
                {
                    using var sub = root.OpenSubKey(subName);
                    var desc = sub?.GetValue("DriverDesc")?.ToString()?.Trim();
                    if (string.IsNullOrWhiteSpace(desc)) continue;
                    var qw = sub?.GetValue("HardwareInformation.qwMemorySize");
                    if (qw is long lVal && lVal > 0)
                        map[desc] = lVal;
                    else if (qw is byte[] bytes && bytes.Length >= 8)
                    {
                        var val = BitConverter.ToInt64(bytes, 0);
                        if (val > 0) map[desc] = val;
                    }
                }
                catch { }
            }
        }
        catch { }
        return map;
    }

    private static List<DisplayHardwareInfo> ReadDisplays()
    {
        var list = new List<DisplayHardwareInfo>();
        try
        {
            var dev = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
            for (uint i = 0; EnumDisplayDevices(null, i, ref dev, 0); i++)
            {
                if ((dev.StateFlags & 0x1) != 0) // DISPLAY_DEVICE_ATTACHED_TO_DESKTOP
                {
                    var dm = new DEVMODE { dmSize = (short)Marshal.SizeOf<DEVMODE>() };
                    if (EnumDisplaySettings(dev.DeviceName, -1, ref dm))
                    {
                        var label = string.IsNullOrWhiteSpace(dev.DeviceString) ? $"Display {i + 1}" : dev.DeviceString.Trim();
                        list.Add(new DisplayHardwareInfo(label, dm.dmPelsWidth, dm.dmPelsHeight, dm.dmDisplayFrequency));
                    }
                }
                dev = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
            }
        }
        catch { }
        return list;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DISPLAY_DEVICE
    {
        public int cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public short dmSpecVersion;
        public short dmDriverVersion;
        public short dmSize;
        public short dmDriverExtra;
        public int dmFields;
        public int dmPositionX;
        public int dmPositionY;
        public int dmDisplayOrientation;
        public int dmDisplayFixedOutput;
        public short dmColor;
        public short dmDuplex;
        public short dmYResolution;
        public short dmTTOption;
        public short dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel;
        public int dmPelsWidth;
        public int dmPelsHeight;
        public int dmDisplayFlags;
        public int dmDisplayFrequency;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplayDevices(string? lpDevice, uint iDevNum, ref DISPLAY_DEVICE lpDisplayDevice, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplaySettings(string lpszDeviceName, int iModeNum, ref DEVMODE lpDevMode);
}
