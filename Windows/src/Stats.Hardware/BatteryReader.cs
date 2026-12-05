using System.Management;
using System.Runtime.InteropServices;
using Stats.Core.Models;

namespace Stats.Hardware;

public sealed class BatteryReader
{
    private readonly HardwareMonitorHost _host;
    private DateTime _lastWmiRead = DateTime.MinValue;
    private double? _designMWh, _fullMWh;
    private int? _cycles;

    public BatteryReader(HardwareMonitorHost host)
    {
        _host = host;
    }

    public BatterySnapshot Read()
    {
        if (!GetSystemPowerStatus(out var sps))
        {
            return new BatterySnapshot { IsPresent = false };
        }

        var noBattery = (sps.BatteryFlag & 128) != 0 || sps.BatteryLifePercent == 255;
        if (noBattery)
        {
            return new BatterySnapshot
            {
                Timestamp = DateTime.Now,
                IsPresent = false,
                IsPluggedIn = true,
                PowerSource = "AC Power"
            };
        }

        var level = Math.Clamp(sps.BatteryLifePercent / 100.0, 0, 1);
        var pluggedIn = sps.ACLineStatus == 1;
        var charging = (sps.BatteryFlag & 8) != 0;
        var charged = pluggedIn && !charging && level >= 0.99;
        int? minutes = sps.BatteryLifeTime >= 0 && sps.BatteryLifeTime < 86400 * 5
            ? sps.BatteryLifeTime / 60
            : null;

        RefreshWmiBatteryMetadata();
        var (voltage, current, power, lhmDesign, lhmFull, temp) = _host.ReadBatterySensors();

        var design = _designMWh ?? lhmDesign;
        var full = _fullMWh ?? lhmFull;
        double? health = design > 0 && full > 0
            ? Math.Clamp(full.Value / design.Value * 100.0, 0, 100)
            : null;

        return new BatterySnapshot
        {
            Timestamp = DateTime.Now,
            IsPresent = true,
            Level = level,
            IsCharging = charging,
            IsPluggedIn = pluggedIn,
            IsCharged = charged,
            PowerSource = pluggedIn ? "AC Power" : "Battery",
            TimeRemainingMinutes = minutes,
            DesignCapacityMWh = design,
            FullChargedCapacityMWh = full,
            HealthPercent = health,
            CycleCount = _cycles,
            TemperatureC = temp,
            VoltageV = voltage,
            PowerWatts = power,
            CurrentAmps = current
        };
    }

    private void RefreshWmiBatteryMetadata()
    {
        if (DateTime.UtcNow - _lastWmiRead < TimeSpan.FromSeconds(60)) return;
        _lastWmiRead = DateTime.UtcNow;

        try
        {
            using var staticData = new ManagementObjectSearcher(@"root\WMI", "SELECT DesignedCapacity FROM BatteryStaticData");
            foreach (var obj in staticData.Get())
            {
                if (obj["DesignedCapacity"] is not null)
                    _designMWh = Convert.ToDouble(obj["DesignedCapacity"]);
                break;
            }
        }
        catch { }

        try
        {
            using var fullData = new ManagementObjectSearcher(@"root\WMI", "SELECT FullChargedCapacity FROM BatteryFullChargedCapacity");
            foreach (var obj in fullData.Get())
            {
                if (obj["FullChargedCapacity"] is not null)
                    _fullMWh = Convert.ToDouble(obj["FullChargedCapacity"]);
                break;
            }
        }
        catch { }

        try
        {
            using var cycleData = new ManagementObjectSearcher(@"root\WMI", "SELECT CycleCount FROM BatteryCycleCount");
            foreach (var obj in cycleData.Get())
            {
                if (obj["CycleCount"] is not null)
                {
                    var c = Convert.ToInt32(obj["CycleCount"]);
                    if (c > 0) _cycles = c;
                }
                break;
            }
        }
        catch { }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);
}
