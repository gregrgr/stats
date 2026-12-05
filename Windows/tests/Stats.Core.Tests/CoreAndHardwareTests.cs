using Stats.Core.Helpers;
using Stats.Core.Localization;
using Stats.Core.Models;
using Stats.Core.Settings;
using Stats.Hardware;
using Xunit;

namespace Stats.Core.Tests;

public class CoreAndHardwareTests
{
    [Fact]
    public void Units_FormatsBytesAndSpeedCorrectly()
    {
        Assert.Equal("0 B", Units.FormatBytes(0));
        Assert.Equal("1.0 GB", Units.FormatBytes(1024L * 1024 * 1024, useMemoryBase: true, decimals: 1));
        Assert.Equal("1.0 MB/s", Units.FormatSpeed(1_000_000, DataSizeBase.Byte, SpeedUnitMode.Auto));
        Assert.Equal("8.0 Mb/s", Units.FormatSpeed(1_000_000, DataSizeBase.Bit, SpeedUnitMode.Auto));
        Assert.Equal("1.50 MB/s", Units.FormatSpeed(1_500_000, DataSizeBase.Byte, SpeedUnitMode.MB));
    }

    [Fact]
    public void Units_FormatsTemperatureAndUptimeCorrectly()
    {
        Assert.Equal("50°C", Units.FormatTemperature(50, TemperatureUnitMode.Celsius));
        Assert.Equal("122°F", Units.FormatTemperature(50, TemperatureUnitMode.Fahrenheit));
        Assert.Equal("2d 3h 15m", Units.FormatUptime(new TimeSpan(2, 3, 15, 0)));
        Assert.Equal("1:30", Units.FormatMinutes(90, longFormat: false));
        Assert.Equal("1h 30m", Units.FormatMinutes(90, longFormat: true));
    }

    [Fact]
    public void ScaleMath_SupportsAllScalingModes()
    {
        var linear = ScaleMath.ScaleValue(ScaleMode.Linear, 50, 100, 0.01, 100, 100);
        Assert.Equal(50, linear, 2);

        var sq = ScaleMath.ScaleValue(ScaleMode.Square, 25, 100, 0.01, 100, 100);
        Assert.Equal(50, sq, 2);

        var fixedClamped = ScaleMath.ScaleValue(ScaleMode.Fixed, 200, 500, 0.01, 100, 100);
        Assert.Equal(100, fixedClamped, 2);

        var logVal = ScaleMath.ScaleValue(ScaleMode.Logarithmic, 10, 100, 1, 100, 100);
        Assert.Equal(50, logVal, 1);
    }

    [Fact]
    public void LineChartData_CircularBufferAndResizeWork()
    {
        var data = new LineChartData(4);
        data.Append(0.1);
        data.Append(0.2);
        data.Append(0.3);
        data.Append(0.4);
        data.Append(0.5);

        var snap = data.Snapshot();
        Assert.Equal(4, snap.Length);
        Assert.Equal(0.2, snap[0]!.Value.Value, 3);
        Assert.Equal(0.5, snap[3]!.Value.Value, 3);

        data.Resize(2);
        var resized = data.Snapshot();
        Assert.Equal(2, resized.Length);
        Assert.Equal(0.4, resized[0]!.Value.Value, 3);
        Assert.Equal(0.5, resized[1]!.Value.Value, 3);
    }

    [Fact]
    public void SColorPalette_ResolvesDynamicAndHexColors()
    {
        var accent = new RgbColor(10, 132, 255);
        var fg = new RgbColor(245, 245, 247);

        Assert.Equal(new RgbColor(48, 209, 88), SColorPalette.Resolve(SColorPalette.Utilization, accent, fg, utilization: 0.25));
        Assert.Equal(new RgbColor(255, 159, 10), SColorPalette.Resolve(SColorPalette.Utilization, accent, fg, utilization: 0.65));
        Assert.Equal(new RgbColor(255, 69, 58), SColorPalette.Resolve(SColorPalette.Utilization, accent, fg, utilization: 0.90));
        Assert.Equal(new RgbColor(255, 69, 58), SColorPalette.Resolve(SColorPalette.Pressure, accent, fg, pressure: RamPressureLevel.Critical));
        Assert.Equal(new RgbColor(18, 52, 86), SColorPalette.Resolve("custom:#123456", accent, fg));
    }

    [Fact]
    public void SettingsStore_SaveLoadExportImportAndPresetsWork()
    {
        var tmpDir = Path.Combine(Path.GetTempPath(), "StatsWinTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmpDir);
        try
        {
            var cfgPath = Path.Combine(tmpDir, "settings.json");
            var exportPath = Path.Combine(tmpDir, "export.json");

            var store = new SettingsStore(cfgPath);
            store.Current.ApplyPreset("Extended");
            store.Current.CombinedModules = true;
            store.Current.TemperatureUnit = TemperatureUnitMode.Fahrenheit;
            store.Save();
            store.ExportTo(exportPath);

            var reloaded = new SettingsStore(cfgPath);
            Assert.True(reloaded.Current.CombinedModules);
            Assert.Equal(TemperatureUnitMode.Fahrenheit, reloaded.Current.TemperatureUnit);
            Assert.True(reloaded.Current.GetModule(ModuleType.Gpu).Enabled);
            Assert.Contains(WidgetType.LineChart, reloaded.Current.GetModule(ModuleType.Cpu).ActiveWidgets);

            reloaded.Reset();
            Assert.False(reloaded.Current.CombinedModules);
            Assert.True(reloaded.ImportFrom(exportPath));
            Assert.True(reloaded.Current.CombinedModules);
        }
        finally
        {
            try { Directory.Delete(tmpDir, true); } catch { }
        }
    }

    [Fact]
    public void Localizer_SwitchesBetweenChineseAndEnglish()
    {
        Localizer.Language = "zh-Hans";
        Assert.Equal("仪表盘", Localizer.T("Dashboard"));
        Assert.Equal("内存", Localizer.T("RAM"));

        Localizer.Language = "en";
        Assert.Equal("Dashboard", Localizer.T("Dashboard"));
        Assert.Equal("RAM", Localizer.T("RAM"));
    }

    [Fact]
    public void HardwareReaders_LiveSmokeTestOnWindows()
    {
        using var host = new HardwareMonitorHost();
        var sysInfo = new SystemInfoReader().Read();
        Assert.False(string.IsNullOrWhiteSpace(sysInfo.CpuName));
        Assert.True(sysInfo.LogicalCores > 0);

        using var cpuReader = new CpuReader(host);
        Thread.Sleep(250);
        var cpu = cpuReader.Read(5, includeProcesses: true);
        Assert.InRange(cpu.TotalUsage, 0, 1);
        Assert.True(cpu.UsagePerCore.Length > 0);

        var ram = new RamReader().Read(5, includeProcesses: true);
        Assert.True(ram.TotalBytes > 0);
        Assert.True(ram.UsedBytes > 0);
        Assert.True(ram.TopProcesses.Count > 0);

        using var diskReader = new DiskReader(host);
        var disk = diskReader.Read();
        Assert.NotEmpty(disk.Drives);
        Assert.NotNull(disk.PrimaryDrive);

        using var netReader = new NetworkReader();
        var net = netReader.Read(fetchPublicIp: false, connectivityHost: "");
        Assert.NotEmpty(net.Adapters);

        var sensors = new SensorsReader(host).Read();
        Assert.NotNull(sensors);

        var clock = new ClockReader().Read(AppSettings.CreateDefault().GetModule(ModuleType.Clock).Clocks);
        Assert.NotEmpty(clock.Clocks);
    }
}
