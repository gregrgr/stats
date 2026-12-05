namespace Stats.Core.Models;

public sealed record TopProcess(
    int Pid,
    string Name,
    double Value,
    string FormattedValue,
    string? ExecutablePath = null
);

public sealed record CpuSnapshot
{
    public DateTime Timestamp { get; init; } = DateTime.Now;
    public double TotalUsage { get; init; }          // 0..1
    public double UserUsage { get; init; }           // 0..1
    public double SystemUsage { get; init; }         // 0..1
    public double IdleUsage { get; init; } = 1.0;    // 0..1
    public double[] UsagePerCore { get; init; } = [];
    public double? TemperatureC { get; init; }
    public double? FrequencyMHz { get; init; }
    public double? PowerWatts { get; init; }
    public double Load1 { get; init; }
    public double Load5 { get; init; }
    public double Load15 { get; init; }
    public TimeSpan Uptime { get; init; }
    public IReadOnlyList<TopProcess> TopProcesses { get; init; } = [];
}

public sealed record GpuDeviceInfo
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "GPU";
    public string Vendor { get; init; } = "";
    public double Utilization { get; init; }         // 0..1
    public double? MemoryUsage { get; init; }        // 0..1
    public long? VramUsedBytes { get; init; }
    public long? VramTotalBytes { get; init; }
    public double? TemperatureC { get; init; }
    public double? CoreClockMHz { get; init; }
    public double? MemoryClockMHz { get; init; }
    public double? FanRpm { get; init; }
    public double? FanPercent { get; init; }
    public double? PowerWatts { get; init; }
}

public sealed record GpuSnapshot
{
    public DateTime Timestamp { get; init; } = DateTime.Now;
    public IReadOnlyList<GpuDeviceInfo> Gpus { get; init; } = [];
    public GpuDeviceInfo? ActiveGpu { get; init; }
    public IReadOnlyList<TopProcess> TopProcesses { get; init; } = [];
}

public sealed record RamSnapshot
{
    public DateTime Timestamp { get; init; } = DateTime.Now;
    public long TotalBytes { get; init; }
    public long UsedBytes { get; init; }
    public long FreeBytes { get; init; }
    public long AppBytes { get; init; }
    public long KernelWiredBytes { get; init; }
    public long CachedBytes { get; init; }
    public long SwapUsedBytes { get; init; }
    public long SwapTotalBytes { get; init; }
    public double UsageRatio => TotalBytes > 0 ? Math.Clamp((double)UsedBytes / TotalBytes, 0, 1) : 0;
    public RamPressureLevel PressureLevel { get; init; } = RamPressureLevel.Normal;
    public double PressureRatio { get; init; }
    public IReadOnlyList<TopProcess> TopProcesses { get; init; } = [];
}

public sealed record DiskDriveInfo
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string MountPoint { get; init; } = "";
    public string Model { get; init; } = "";
    public string FileSystem { get; init; } = "";
    public bool IsRemovable { get; init; }
    public long TotalBytes { get; init; }
    public long FreeBytes { get; init; }
    public long UsedBytes => Math.Max(0, TotalBytes - FreeBytes);
    public double UsageRatio => TotalBytes > 0 ? Math.Clamp((double)UsedBytes / TotalBytes, 0, 1) : 0;
    public long ReadBytesPerSec { get; init; }
    public long WriteBytesPerSec { get; init; }
    public double? SmartTemperatureC { get; init; }
    public double? SmartRemainingLifePct { get; init; }
    public long? SmartTotalWrittenBytes { get; init; }
    public long? SmartTotalReadBytes { get; init; }
    public int? SmartPowerOnHours { get; init; }
}

public sealed record DiskSnapshot
{
    public DateTime Timestamp { get; init; } = DateTime.Now;
    public IReadOnlyList<DiskDriveInfo> Drives { get; init; } = [];
    public DiskDriveInfo? PrimaryDrive { get; init; }
    public long TotalReadBytesPerSec { get; init; }
    public long TotalWriteBytesPerSec { get; init; }
    public IReadOnlyList<TopProcess> TopProcesses { get; init; } = [];
}

public enum SensorCategory
{
    Temperature,
    Voltage,
    Power,
    Current,
    Clock,
    Fan,
    Load,
    Other
}

public sealed record SensorReading
{
    public string Key { get; init; } = "";
    public string Name { get; init; } = "";
    public string Group { get; init; } = "";
    public SensorCategory Category { get; init; }
    public double Value { get; init; }
    public double? MinValue { get; init; }
    public double? MaxValue { get; init; }
    public double? NormalizedPercent { get; init; }  // 0..1 for fans / load
    public string Unit { get; init; } = "";
}

public sealed record SensorsSnapshot
{
    public DateTime Timestamp { get; init; } = DateTime.Now;
    public IReadOnlyList<SensorReading> Sensors { get; init; } = [];
    public IReadOnlyList<SensorReading> Fans { get; init; } = [];
    public bool HasHardwareDriverAccess { get; init; }
}

public sealed record NetworkAdapterDetails
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    public string TypeName { get; init; } = "Ethernet";
    public bool IsWifi { get; init; }
    public bool IsUp { get; init; }
    public long LinkSpeedBitsPerSec { get; init; }
    public string MacAddress { get; init; } = "";
    public string? WifiSsid { get; init; }
    public string? WifiSignal { get; init; }
    public string? WifiProtocol { get; init; }
    public string LocalIpv4 { get; init; } = "";
    public string LocalIpv6 { get; init; } = "";
    public IReadOnlyList<string> DnsServers { get; init; } = [];
}

public sealed record NetworkSnapshot
{
    public DateTime Timestamp { get; init; } = DateTime.Now;
    public IReadOnlyList<NetworkAdapterDetails> Adapters { get; init; } = [];
    public NetworkAdapterDetails? ActiveAdapter { get; init; }
    public long UploadBytesPerSec { get; init; }
    public long DownloadBytesPerSec { get; init; }
    public long TotalUploadBytes { get; init; }
    public long TotalDownloadBytes { get; init; }
    public string? PublicIpv4 { get; init; }
    public string? PublicIpv6 { get; init; }
    public string? PublicCountryCode { get; init; }
    public bool IsInternetConnected { get; init; }
    public double? LatencyMs { get; init; }
    public double? JitterMs { get; init; }
    public IReadOnlyList<TopProcess> TopProcesses { get; init; } = [];
}

public sealed record BatterySnapshot
{
    public DateTime Timestamp { get; init; } = DateTime.Now;
    public bool IsPresent { get; init; }
    public double Level { get; init; }               // 0..1
    public bool IsCharging { get; init; }
    public bool IsPluggedIn { get; init; }
    public bool IsCharged { get; init; }
    public string PowerSource { get; init; } = "AC Power";
    public int? TimeRemainingMinutes { get; init; }
    public double? DesignCapacityMWh { get; init; }
    public double? FullChargedCapacityMWh { get; init; }
    public double? HealthPercent { get; init; }
    public int? CycleCount { get; init; }
    public double? TemperatureC { get; init; }
    public double? VoltageV { get; init; }
    public double? PowerWatts { get; init; }
    public double? CurrentAmps { get; init; }
}

public sealed record BluetoothDeviceInfo
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Address { get; init; } = "";
    public bool IsConnected { get; init; }
    public int? BatteryPercent { get; init; }
    public string DeviceClass { get; init; } = "Bluetooth";
}

public sealed record BluetoothSnapshot
{
    public DateTime Timestamp { get; init; } = DateTime.Now;
    public IReadOnlyList<BluetoothDeviceInfo> Devices { get; init; } = [];
}

public sealed record WorldClockSnapshot
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string TimeZoneId { get; init; } = "";
    public string Format { get; init; } = "HH:mm:ss";
    public bool ShowInBar { get; init; }
    public bool ShowInPopup { get; init; } = true;
    public string FormattedTime { get; init; } = "";
    public string FormattedDate { get; init; } = "";
    public string OffsetLabel { get; init; } = "";
}

public sealed record ClockSnapshot
{
    public DateTime Timestamp { get; init; } = DateTime.Now;
    public IReadOnlyList<WorldClockSnapshot> Clocks { get; init; } = [];
}

public sealed record MemoryDimmInfo(string Size, string Speed, string MemoryType, string Slot, string Bank);
public sealed record DisplayHardwareInfo(string Name, int Width, int Height, int RefreshRateHz);
public sealed record DiskHardwareInfo(string Name, long SizeBytes);
public sealed record GpuHardwareInfo(string Name, long? VramBytes);

public sealed record SystemHardwareInfo
{
    public string MachineName { get; init; } = Environment.MachineName;
    public string Manufacturer { get; init; } = "";
    public string Model { get; init; } = "";
    public string OsCaption { get; init; } = "";
    public string OsVersion { get; init; } = "";
    public string OsBuild { get; init; } = "";
    public string CpuName { get; init; } = "";
    public int PhysicalCores { get; init; }
    public int LogicalCores { get; init; }
    public IReadOnlyList<MemoryDimmInfo> MemoryDimms { get; init; } = [];
    public IReadOnlyList<GpuHardwareInfo> Gpus { get; init; } = [];
    public IReadOnlyList<DiskHardwareInfo> Disks { get; init; } = [];
    public IReadOnlyList<DisplayHardwareInfo> Displays { get; init; } = [];
    public string Motherboard { get; init; } = "";
    public string SerialNumber { get; init; } = "";
    public DateTime BootTime { get; init; } = DateTime.Now;
}
