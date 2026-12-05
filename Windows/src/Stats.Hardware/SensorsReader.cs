using System.Management;
using Stats.Core.Models;

namespace Stats.Hardware;

public sealed class SensorsReader
{
    private readonly HardwareMonitorHost _host;

    public SensorsReader(HardwareMonitorHost host)
    {
        _host = host;
    }

    public SensorsSnapshot Read()
    {
        var (sensors, fans) = _host.ReadAllSensors();

        // Fallback to ACPI thermal zones if LHM returned no temperatures
        if (!sensors.Any(s => s.Category == SensorCategory.Temperature))
        {
            try
            {
                using var searcher = new ManagementObjectSearcher(@"root\WMI", "SELECT InstanceName, CurrentTemperature FROM MSAcpi_ThermalZoneTemperature");
                int idx = 0;
                foreach (var obj in searcher.Get())
                {
                    if (obj["CurrentTemperature"] is null) continue;
                    var kelvinTenths = Convert.ToDouble(obj["CurrentTemperature"]);
                    var celsius = (kelvinTenths / 10.0) - 273.15;
                    if (celsius > 5 && celsius < 130)
                    {
                        var name = obj["InstanceName"]?.ToString() ?? $"Thermal Zone {++idx}";
                        sensors.Add(new SensorReading
                        {
                            Key = $"acpi:{idx}",
                            Name = name,
                            Group = "ACPI",
                            Category = SensorCategory.Temperature,
                            Value = celsius,
                            Unit = "°C"
                        });
                    }
                }
            }
            catch { }
        }

        return new SensorsSnapshot
        {
            Timestamp = DateTime.Now,
            Sensors = sensors,
            Fans = fans,
            HasHardwareDriverAccess = _host.IsInitialized && (sensors.Count > 0 || fans.Count > 0)
        };
    }
}
