using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Stats.App.Controls.Charts;
using Stats.App.Resources;
using Stats.App.Services;
using Stats.Core.Helpers;
using Stats.Core.Localization;
using Stats.Core.Models;
using Color = System.Windows.Media.Color;

namespace Stats.App.Views.Popups;

public sealed class CpuPopupView : StackPanel, IPopupContent
{
    public ModuleType Module => ModuleType.Cpu;

    private readonly PieChartControl _pie = new() { Width = 116, Height = 116, LineWidth = 11 };
    private readonly TextBlock _tempVal, _freqVal, _uptimeVal;
    private readonly LineChartControl _lineChart = new() { Height = 80 };
    private readonly ColumnChartControl _coreChart = new() { Height = 54, Margin = new Thickness(0, 6, 0, 0) };
    private readonly TextBlock _sysVal, _userVal, _idleVal, _powerVal;
    private readonly TextBlock _load1Val, _load5Val, _load15Val;
    private readonly TopProcessesSection _procs = new();

    public CpuPopupView()
    {
        var dash = new Grid { Height = 132, Margin = new Thickness(0, 2, 0, 2) };
        dash.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        dash.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        Grid.SetColumn(_pie, 0);
        dash.Children.Add(_pie);

        var rightMetrics = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        (var tempRow, _tempVal) = PopupUi.CreateDashboardMetric(IconKind.Thermometer, Localizer.T("Temperature"));
        (var freqRow, _freqVal) = PopupUi.CreateDashboardMetric(IconKind.Bolt, Localizer.T("Frequency"));
        (var upRow, _uptimeVal) = PopupUi.CreateDashboardMetric(IconKind.Timer, Localizer.T("Uptime"));
        rightMetrics.Children.Add(tempRow);
        rightMetrics.Children.Add(freqRow);
        rightMetrics.Children.Add(upRow);
        Grid.SetColumn(rightMetrics, 1);
        dash.Children.Add(rightMetrics);
        Children.Add(dash);

        Children.Add(PopupUi.CreateSectionSeparator(Localizer.T("Usage history")));
        Children.Add(_lineChart);
        Children.Add(_coreChart);

        Children.Add(PopupUi.CreateSectionSeparator(Localizer.T("Details")));
        (var rSys, _sysVal) = PopupUi.CreateDetailRow(Localizer.T("System"), "0%", Color.FromRgb(255, 69, 58));
        (var rUsr, _userVal) = PopupUi.CreateDetailRow(Localizer.T("User"), "0%", Color.FromRgb(10, 132, 255));
        (var rIdl, _idleVal) = PopupUi.CreateDetailRow(Localizer.T("Idle"), "100%", Color.FromRgb(142, 142, 147));
        (var rPwr, _powerVal) = PopupUi.CreateDetailRow(Localizer.T("Power"), "n/a");
        Children.Add(rSys);
        Children.Add(rUsr);
        Children.Add(rIdl);
        Children.Add(rPwr);

        Children.Add(PopupUi.CreateSectionSeparator(Localizer.T("Average load")));
        var loadGrid = new Grid { Margin = new Thickness(0, 2, 0, 2) };
        for (var i = 0; i < 3; i++) loadGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        (_load1Val, var c1) = CreateLoadCard(Localizer.T("1 minute"));
        (_load5Val, var c5) = CreateLoadCard(Localizer.T("5 minutes"));
        (_load15Val, var c15) = CreateLoadCard(Localizer.T("15 minutes"));
        Grid.SetColumn(c1, 0); Grid.SetColumn(c5, 1); Grid.SetColumn(c15, 2);
        loadGrid.Children.Add(c1); loadGrid.Children.Add(c5); loadGrid.Children.Add(c15);
        Children.Add(loadGrid);

        Children.Add(_procs);
    }

    private static (TextBlock Val, Border Card) CreateLoadCard(string label)
    {
        var pal = ThemeManager.Current;
        var val = new TextBlock
        {
            Text = "0.00",
            FontFamily = VectorIcons.DisplayFont,
            FontSize = 15,
            FontWeight = FontWeights.SemiBold,
            Foreground = pal.PrimaryTextBrush,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        var lbl = new TextBlock
        {
            Text = label,
            FontFamily = VectorIcons.UiFont,
            FontSize = 11,
            Foreground = pal.SecondaryTextBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 1, 0, 0)
        };
        var sp = new StackPanel();
        sp.Children.Add(val);
        sp.Children.Add(lbl);
        var card = new Border
        {
            Background = pal.CardBgBrush,
            BorderBrush = pal.BorderBrush,
            BorderThickness = new Thickness(0.8),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(6, 7, 6, 7),
            Margin = new Thickness(3, 0, 3, 0),
            Child = sp
        };
        return (val, card);
    }

    public void Refresh(TelemetryHub hub)
    {
        var s = hub.Store.Current;
        var mod = s.GetModule(ModuleType.Cpu);
        var cpu = hub.Cpu;

        var cSys = ThemeManager.ResolveColor(mod.SecondaryColor);
        var cUsr = ThemeManager.ResolveColor(mod.PrimaryColor);
        var cChart = ThemeManager.ResolveColor(mod.ChartColor, cpu.TotalUsage);

        _pie.Update(cpu.TotalUsage, [(cpu.SystemUsage, cSys), (cpu.UserUsage, cUsr)]);
        _tempVal.Text = cpu.TemperatureC.HasValue ? Units.FormatTemperature(cpu.TemperatureC.Value, s.TemperatureUnit) : "n/a";
        _freqVal.Text = cpu.FrequencyMHz.HasValue ? Units.FormatFrequency(cpu.FrequencyMHz.Value) : "n/a";
        _uptimeVal.Text = Units.FormatUptime(cpu.Uptime);

        _lineChart.StrokeColor = cChart;
        _lineChart.Scale = mod.ChartScale;
        _lineChart.FixedScale = mod.ChartFixedScale;
        _lineChart.Update(hub.CpuHistory);

        _coreChart.BarColor = cUsr;
        _coreChart.Update(cpu.UsagePerCore);

        _sysVal.Text = $"{cpu.SystemUsage * 100:0.0}%";
        _userVal.Text = $"{cpu.UserUsage * 100:0.0}%";
        _idleVal.Text = $"{cpu.IdleUsage * 100:0.0}%";
        _powerVal.Text = cpu.PowerWatts.HasValue ? $"{cpu.PowerWatts.Value:0.0} W" : "n/a";

        _load1Val.Text = $"{cpu.Load1:0.00}";
        _load5Val.Text = $"{cpu.Load5:0.00}";
        _load15Val.Text = $"{cpu.Load15:0.00}";

        _procs.Visibility = mod.TopProcessesCount > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (mod.TopProcessesCount > 0) _procs.Update(cpu.TopProcesses);
    }

    public void ApplyTheme() => _pie.InvalidateVisual();
}

public sealed class GpuPopupView : StackPanel, IPopupContent
{
    public ModuleType Module => ModuleType.Gpu;

    private readonly PieChartControl _pie = new() { Width = 116, Height = 116, LineWidth = 11 };
    private readonly TextBlock _vramVal, _tempVal, _powerVal;
    private readonly LineChartControl _utilChart = new() { Height = 80 };
    private readonly LineChartControl _memChart = new() { Height = 52 };
    private readonly TextBlock _nameVal, _coreClkVal, _memClkVal, _fanVal;
    private readonly TopProcessesSection _procs = new();

    public GpuPopupView()
    {
        var dash = new Grid { Height = 132, Margin = new Thickness(0, 2, 0, 2) };
        dash.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        dash.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        Grid.SetColumn(_pie, 0);
        dash.Children.Add(_pie);

        var right = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        (var vRow, _vramVal) = PopupUi.CreateDashboardMetric(IconKind.Ram, Localizer.T("VRAM"));
        (var tRow, _tempVal) = PopupUi.CreateDashboardMetric(IconKind.Thermometer, Localizer.T("Temperature"));
        (var pRow, _powerVal) = PopupUi.CreateDashboardMetric(IconKind.Bolt, Localizer.T("Power"));
        right.Children.Add(vRow); right.Children.Add(tRow); right.Children.Add(pRow);
        Grid.SetColumn(right, 1);
        dash.Children.Add(right);
        Children.Add(dash);

        Children.Add(PopupUi.CreateSectionSeparator(Localizer.T("Usage history")));
        Children.Add(_utilChart);

        Children.Add(PopupUi.CreateSectionSeparator(Localizer.T("Memory usage history")));
        Children.Add(_memChart);

        Children.Add(PopupUi.CreateSectionSeparator(Localizer.T("Details")));
        (var rName, _nameVal) = PopupUi.CreateDetailRow(Localizer.T("Graphics"), "n/a");
        (var rCore, _coreClkVal) = PopupUi.CreateDetailRow(Localizer.T("Core clock"), "n/a");
        (var rMem, _memClkVal) = PopupUi.CreateDetailRow(Localizer.T("Memory clock"), "n/a");
        (var rFan, _fanVal) = PopupUi.CreateDetailRow(Localizer.T("Fans"), "n/a");
        Children.Add(rName); Children.Add(rCore); Children.Add(rMem); Children.Add(rFan);

        Children.Add(_procs);
    }

    public void Refresh(TelemetryHub hub)
    {
        var s = hub.Store.Current;
        var mod = s.GetModule(ModuleType.Gpu);
        var gpu = hub.Gpu.ActiveGpu;

        var cMain = ThemeManager.ResolveColor(mod.ChartColor, gpu?.Utilization ?? 0);
        _pie.Update(gpu?.Utilization ?? 0, [(gpu?.Utilization ?? 0, cMain)]);

        _vramVal.Text = gpu?.VramUsedBytes is not null
            ? gpu.VramTotalBytes is not null
                ? $"{Units.FormatCompactMemory(gpu.VramUsedBytes.Value)} / {Units.FormatCompactMemory(gpu.VramTotalBytes.Value)}"
                : Units.FormatBytes(gpu.VramUsedBytes.Value)
            : gpu?.MemoryUsage is not null ? $"{gpu.MemoryUsage * 100:0}%" : "n/a";
        _tempVal.Text = gpu?.TemperatureC is not null ? Units.FormatTemperature(gpu.TemperatureC.Value, s.TemperatureUnit) : "n/a";
        _powerVal.Text = gpu?.PowerWatts is not null ? $"{gpu.PowerWatts.Value:0.0} W" : "n/a";

        _utilChart.StrokeColor = cMain;
        _utilChart.Update(hub.GpuHistory);

        _memChart.StrokeColor = Color.FromRgb(191, 90, 242);
        _memChart.Update(hub.GpuMemoryHistory);

        _nameVal.Text = gpu?.Name ?? "n/a";
        _coreClkVal.Text = gpu?.CoreClockMHz is not null ? Units.FormatFrequency(gpu.CoreClockMHz.Value) : "n/a";
        _memClkVal.Text = gpu?.MemoryClockMHz is not null ? Units.FormatFrequency(gpu.MemoryClockMHz.Value) : "n/a";
        _fanVal.Text = gpu?.FanRpm is not null ? $"{gpu.FanRpm.Value:0} RPM" : gpu?.FanPercent is not null ? $"{gpu.FanPercent.Value * 100:0}%" : "n/a";

        _procs.Visibility = mod.TopProcessesCount > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (mod.TopProcessesCount > 0) _procs.Update(hub.Gpu.TopProcesses);
    }

    public void ApplyTheme() => _pie.InvalidateVisual();
}

public sealed class RamPopupView : StackPanel, IPopupContent
{
    public ModuleType Module => ModuleType.Ram;

    private readonly PieChartControl _pie = new() { Width = 116, Height = 116, LineWidth = 11 };
    private readonly TextBlock _usageVal, _pressureVal, _swapVal;
    private readonly LineChartControl _chart = new() { Height = 80 };
    private readonly BarChartControl _bar = new() { Height = 10, Margin = new Thickness(0, 6, 0, 6) };
    private readonly TextBlock _usedVal, _appVal, _wiredVal, _cachedVal, _freeVal, _pressLevelVal;
    private readonly TopProcessesSection _procs = new();

    public RamPopupView()
    {
        var dash = new Grid { Height = 132, Margin = new Thickness(0, 2, 0, 2) };
        dash.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        dash.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        Grid.SetColumn(_pie, 0);
        dash.Children.Add(_pie);

        var right = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        (var uRow, _usageVal) = PopupUi.CreateDashboardMetric(IconKind.Ram, Localizer.T("Usage"));
        (var pRow, _pressureVal) = PopupUi.CreateDashboardMetric(IconKind.Pulse, Localizer.T("Memory pressure"));
        (var sRow, _swapVal) = PopupUi.CreateDashboardMetric(IconKind.Drive, "SWAP");
        right.Children.Add(uRow); right.Children.Add(pRow); right.Children.Add(sRow);
        Grid.SetColumn(right, 1);
        dash.Children.Add(right);
        Children.Add(dash);

        Children.Add(PopupUi.CreateSectionSeparator(Localizer.T("Usage history")));
        Children.Add(_chart);

        Children.Add(PopupUi.CreateSectionSeparator(Localizer.T("Details")));
        (var rUsed, _usedVal) = PopupUi.CreateDetailRow(Localizer.T("Used"), "0 GB");
        Children.Add(rUsed);
        Children.Add(_bar);
        (var rApp, _appVal) = PopupUi.CreateDetailRow(Localizer.T("App"), "0 GB", Color.FromRgb(10, 132, 255));
        (var rWir, _wiredVal) = PopupUi.CreateDetailRow(Localizer.T("Wired"), "0 GB", Color.FromRgb(255, 159, 10));
        (var rCch, _cachedVal) = PopupUi.CreateDetailRow(Localizer.T("Cached"), "0 GB", Color.FromRgb(255, 55, 95));
        (var rFre, _freeVal) = PopupUi.CreateDetailRow(Localizer.T("Free"), "0 GB", Color.FromRgb(142, 142, 147));
        (var rPrs, _pressLevelVal) = PopupUi.CreateDetailRow(Localizer.T("Memory pressure"), Localizer.T("Normal"));
        Children.Add(rApp); Children.Add(rWir); Children.Add(rCch); Children.Add(rFre); Children.Add(rPrs);

        Children.Add(_procs);
    }

    public void Refresh(TelemetryHub hub)
    {
        var mod = hub.Store.Current.GetModule(ModuleType.Ram);
        var ram = hub.Ram;

        var cApp = ThemeManager.ResolveColor(mod.PrimaryColor);
        var cWir = ThemeManager.ResolveColor(mod.TertiaryColor);
        var cChart = ThemeManager.ResolveColor(mod.ChartColor, ram.UsageRatio, ram.PressureLevel);

        double t = Math.Max(1, ram.TotalBytes);
        double appR = ram.AppBytes / t;
        double wirR = ram.KernelWiredBytes / t;

        _pie.Update(ram.UsageRatio, [(appR, cApp), (wirR, cWir)]);
        _usageVal.Text = $"{Units.FormatCompactMemory(ram.UsedBytes)} / {Units.FormatCompactMemory(ram.TotalBytes)}";
        _pressureVal.Text = $"{ram.PressureRatio * 100:0}%";
        _swapVal.Text = ram.SwapTotalBytes > 0 ? Units.FormatBytes(ram.SwapUsedBytes) : "0 B";

        _chart.StrokeColor = cChart;
        _chart.Scale = mod.ChartScale;
        _chart.FixedScale = mod.ChartFixedScale;
        _chart.Update(hub.RamHistory);

        _bar.Update((appR, cApp), (wirR, cWir));
        _usedVal.Text = $"{Units.FormatBytes(ram.UsedBytes)} / {Units.FormatBytes(ram.TotalBytes)}";
        _appVal.Text = Units.FormatBytes(ram.AppBytes);
        _wiredVal.Text = Units.FormatBytes(ram.KernelWiredBytes);
        _cachedVal.Text = Units.FormatBytes(ram.CachedBytes);
        _freeVal.Text = Units.FormatBytes(ram.FreeBytes);

        _pressLevelVal.Text = Localizer.T(ram.PressureLevel.ToString());
        _pressLevelVal.Foreground = ThemeManager.ResolveBrush(SColorPalette.Pressure, pressure: ram.PressureLevel);

        _procs.Visibility = mod.TopProcessesCount > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (mod.TopProcessesCount > 0) _procs.Update(ram.TopProcesses);
    }

    public void ApplyTheme() => _pie.InvalidateVisual();
}

public sealed class DiskPopupView : StackPanel, IPopupContent
{
    public ModuleType Module => ModuleType.Disk;

    private readonly PieChartControl _pie = new() { Width = 116, Height = 116, LineWidth = 11 };
    private readonly TextBlock _freeVal, _usedVal, _readVal, _writeVal;
    private readonly NetworkChartControl _ioChart = new() { Height = 84 };
    private readonly StackPanel _smartContainer = new();
    private readonly TextBlock _smartModel, _smartFs, _smartTemp, _smartHealth, _smartWritten, _smartHours;
    private readonly StackPanel _drivesPanel = new();
    private readonly TopProcessesSection _procs = new();

    public DiskPopupView()
    {
        var dash = new Grid { Height = 152, Margin = new Thickness(0, 2, 0, 2) };
        dash.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        dash.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        Grid.SetColumn(_pie, 0);
        dash.Children.Add(_pie);

        var right = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        (var fRow, _freeVal) = PopupUi.CreateDashboardMetric(IconKind.Disk, Localizer.T("Free"));
        (var uRow, _usedVal) = PopupUi.CreateDashboardMetric(IconKind.Drive, Localizer.T("Used"));
        (var rRow, _readVal) = PopupUi.CreateDashboardMetric(IconKind.ArrowDown, Localizer.T("Read"), iconColor: Color.FromRgb(10, 132, 255));
        (var wRow, _writeVal) = PopupUi.CreateDashboardMetric(IconKind.ArrowUp, Localizer.T("Write"), iconColor: Color.FromRgb(255, 69, 58));
        right.Children.Add(fRow); right.Children.Add(uRow); right.Children.Add(rRow); right.Children.Add(wRow);
        Grid.SetColumn(right, 1);
        dash.Children.Add(right);
        Children.Add(dash);

        Children.Add(PopupUi.CreateSectionSeparator(Localizer.T("Usage history")));
        _ioChart.SpeedFormatter = v => Units.FormatSpeed((long)v);
        Children.Add(_ioChart);

        var toggleBtn = PopupUi.CreateMiniIconButton(IconKind.ChevronDown, "SMART", () =>
        {
            _smartContainer.Visibility = _smartContainer.Visibility == Visibility.Visible
                ? Visibility.Collapsed
                : Visibility.Visible;
        });
        Children.Add(PopupUi.CreateSectionSeparator(Localizer.T("Details"), toggleBtn));
        (var rModel, _smartModel) = PopupUi.CreateDetailRow("Model", "n/a");
        (var rFs, _smartFs) = PopupUi.CreateDetailRow(Localizer.T("File system"), "NTFS");
        (var rTmp, _smartTemp) = PopupUi.CreateDetailRow(Localizer.T("Temperature"), "n/a");
        (var rHlth, _smartHealth) = PopupUi.CreateDetailRow(Localizer.T("Health"), "n/a");
        (var rWrt, _smartWritten) = PopupUi.CreateDetailRow(Localizer.T("Total written"), "n/a");
        (var rHrs, _smartHours) = PopupUi.CreateDetailRow(Localizer.T("Power on hours"), "n/a");
        _smartContainer.Children.Add(rModel);
        _smartContainer.Children.Add(rFs);
        _smartContainer.Children.Add(rTmp);
        _smartContainer.Children.Add(rHlth);
        _smartContainer.Children.Add(rWrt);
        _smartContainer.Children.Add(rHrs);
        Children.Add(_smartContainer);

        Children.Add(PopupUi.CreateSectionSeparator(Localizer.T("Disks")));
        Children.Add(_drivesPanel);

        Children.Add(_procs);
    }

    public void Refresh(TelemetryHub hub)
    {
        var s = hub.Store.Current;
        var mod = s.GetModule(ModuleType.Disk);
        var disk = hub.Disk;
        var primary = disk.PrimaryDrive;

        var cMain = ThemeManager.ResolveColor(mod.PrimaryColor);
        var cWrite = ThemeManager.ResolveColor(mod.SecondaryColor);

        _pie.Update(primary?.UsageRatio ?? 0, [(primary?.UsageRatio ?? 0, cMain)]);
        _freeVal.Text = primary is not null ? Units.FormatBytes(primary.FreeBytes, false) : "n/a";
        _usedVal.Text = primary is not null ? Units.FormatBytes(primary.UsedBytes, false) : "n/a";
        _readVal.Text = Units.FormatSpeed(disk.TotalReadBytesPerSec, mod.SpeedBase, mod.SpeedUnit);
        _writeVal.Text = Units.FormatSpeed(disk.TotalWriteBytesPerSec, mod.SpeedBase, mod.SpeedUnit);

        _ioChart.UploadColor = cWrite;
        _ioChart.DownloadColor = cMain;
        _ioChart.ReverseOrder = mod.ReverseOrder;
        _ioChart.Update(hub.DiskActivityHistory);

        if (primary is not null)
        {
            _smartModel.Text = string.IsNullOrWhiteSpace(primary.Model) ? primary.Name : primary.Model;
            _smartFs.Text = primary.FileSystem;
            _smartTemp.Text = primary.SmartTemperatureC.HasValue ? Units.FormatTemperature(primary.SmartTemperatureC.Value, s.TemperatureUnit) : "n/a";
            _smartHealth.Text = primary.SmartRemainingLifePct.HasValue ? $"{primary.SmartRemainingLifePct.Value:0}%" : "n/a";
            _smartWritten.Text = primary.SmartTotalWrittenBytes.HasValue ? Units.FormatBytes(primary.SmartTotalWrittenBytes.Value, false) : "n/a";
            _smartHours.Text = primary.SmartPowerOnHours.HasValue ? $"{primary.SmartPowerOnHours.Value} h" : "n/a";
        }

        var pal = ThemeManager.Current;
        _drivesPanel.Children.Clear();
        foreach (var d in disk.Drives)
        {
            var card = new Border
            {
                Background = pal.CardBgBrush,
                BorderBrush = pal.BorderBrush,
                BorderThickness = new Thickness(0.8),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(10, 7, 10, 8),
                Margin = new Thickness(0, 0, 0, 6),
                Cursor = Cursors.Hand,
                ToolTip = $"Open {d.MountPoint}"
            };
            var sp = new StackPanel();
            var topRow = new Grid();
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var nameTb = new TextBlock
            {
                Text = d.Name,
                FontFamily = VectorIcons.UiFont,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = pal.PrimaryTextBrush,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            var pctTb = new TextBlock
            {
                Text = $"{Units.FormatBytes(d.FreeBytes, false)} {Localizer.T("Free")}",
                FontFamily = VectorIcons.UiFont,
                FontSize = 12,
                Foreground = pal.SecondaryTextBrush
            };
            Grid.SetColumn(nameTb, 0); Grid.SetColumn(pctTb, 1);
            topRow.Children.Add(nameTb); topRow.Children.Add(pctTb);

            var bar = new BarChartControl { Height = 7, Margin = new Thickness(0, 6, 0, 4) };
            bar.Update((d.UsageRatio, ThemeManager.ResolveColor(SColorPalette.Utilization, d.UsageRatio)));

            var subTb = new TextBlock
            {
                Text = $"{Units.FormatBytes(d.UsedBytes, false)} / {Units.FormatBytes(d.TotalBytes, false)} · ↓{Units.FormatSpeed(d.ReadBytesPerSec)} ↑{Units.FormatSpeed(d.WriteBytesPerSec)}",
                FontFamily = VectorIcons.UiFont,
                FontSize = 11,
                Foreground = pal.TertiaryTextBrush
            };

            sp.Children.Add(topRow);
            sp.Children.Add(bar);
            sp.Children.Add(subTb);
            card.Child = sp;
            card.MouseLeftButtonUp += (_, _) =>
            {
                try { Process.Start(new ProcessStartInfo("explorer.exe", d.MountPoint) { UseShellExecute = true }); } catch { }
            };
            _drivesPanel.Children.Add(card);
        }

        _procs.Visibility = mod.TopProcessesCount > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (mod.TopProcessesCount > 0) _procs.Update(disk.TopProcesses);
    }

    public void ApplyTheme() => _pie.InvalidateVisual();
}

public sealed class NetworkPopupView : StackPanel, IPopupContent
{
    public ModuleType Module => ModuleType.Network;

    private readonly TextBlock _upSpeedVal, _downSpeedVal;
    private readonly TextBlock _statusVal, _latencyVal, _jitterVal;
    private readonly NetworkChartControl _bwChart = new() { Height = 88 };
    private readonly GridChartControl _connGrid = new() { Height = 36 };
    private readonly TextBlock _totalUpVal, _totalDownVal;
    private readonly TextBlock _ifaceVal, _ifaceStatusVal, _macVal, _ssidVal, _linkVal, _dnsVal;
    private readonly TextBlock _localIpVal, _publicIpVal;
    private readonly TopProcessesSection _procs = new();
    private readonly TelemetryHub _hub;

    public NetworkPopupView(TelemetryHub hub)
    {
        _hub = hub;

        var dash = new Grid { Height = 132, Margin = new Thickness(0, 2, 0, 2) };
        dash.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        dash.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        (var upCard, _upSpeedVal) = PopupUi.CreateDashboardMetric(IconKind.ArrowUp, Localizer.T("Uploading"), "0 B/s", Color.FromRgb(255, 69, 58));
        (var dnCard, _downSpeedVal) = PopupUi.CreateDashboardMetric(IconKind.ArrowDown, Localizer.T("Downloading"), "0 B/s", Color.FromRgb(10, 132, 255));
        _upSpeedVal.FontSize = 17;
        _downSpeedVal.FontSize = 17;
        left.Children.Add(upCard);
        left.Children.Add(dnCard);
        Grid.SetColumn(left, 0);
        dash.Children.Add(left);

        var right = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        (var stRow, _statusVal) = PopupUi.CreateDashboardMetric(IconKind.Globe, Localizer.T("Internet connection"));
        (var latRow, _latencyVal) = PopupUi.CreateDashboardMetric(IconKind.Timer, Localizer.T("Latency"));
        (var jitRow, _jitterVal) = PopupUi.CreateDashboardMetric(IconKind.Pulse, Localizer.T("Jitter"));
        right.Children.Add(stRow); right.Children.Add(latRow); right.Children.Add(jitRow);
        Grid.SetColumn(right, 1);
        dash.Children.Add(right);
        Children.Add(dash);

        Children.Add(PopupUi.CreateSectionSeparator(Localizer.T("Usage history")));
        _bwChart.SpeedFormatter = v => Units.FormatSpeed((long)v);
        Children.Add(_bwChart);

        Children.Add(PopupUi.CreateSectionSeparator(Localizer.T("Connectivity history")));
        Children.Add(_connGrid);

        var resetBtn = PopupUi.CreateMiniIconButton(IconKind.Reset, Localizer.T("Reset"), () => _hub.ResetNetworkTotals());
        Children.Add(PopupUi.CreateSectionSeparator(Localizer.T("Details"), resetBtn));
        (var rTu, _totalUpVal) = PopupUi.CreateDetailRow(Localizer.T("Total upload"), "0 B", Color.FromRgb(255, 69, 58));
        (var rTd, _totalDownVal) = PopupUi.CreateDetailRow(Localizer.T("Total download"), "0 B", Color.FromRgb(10, 132, 255));
        Children.Add(rTu); Children.Add(rTd);

        Children.Add(PopupUi.CreateSectionSeparator(Localizer.T("Interface")));
        (var rIf, _ifaceVal) = PopupUi.CreateDetailRow(Localizer.T("Interface"), "n/a");
        (var rSt, _ifaceStatusVal) = PopupUi.CreateDetailRow(Localizer.T("Status"), "n/a");
        (var rSsid, _ssidVal) = PopupUi.CreateDetailRow("Wi-Fi SSID", "—");
        (var rMac, _macVal) = PopupUi.CreateDetailRow(Localizer.T("MAC address"), "n/a", copyable: true);
        (var rLnk, _linkVal) = PopupUi.CreateDetailRow(Localizer.T("Link speed"), "n/a");
        (var rDns, _dnsVal) = PopupUi.CreateDetailRow(Localizer.T("DNS servers"), "n/a", copyable: true);
        Children.Add(rIf); Children.Add(rSt); Children.Add(rSsid); Children.Add(rMac); Children.Add(rLnk); Children.Add(rDns);

        var refreshIpBtn = PopupUi.CreateMiniIconButton(IconKind.Refresh, Localizer.T("Refresh"), () => _hub.RefreshPublicIp());
        Children.Add(PopupUi.CreateSectionSeparator(Localizer.T("Address"), refreshIpBtn));
        (var rLip, _localIpVal) = PopupUi.CreateDetailRow(Localizer.T("Local IP"), "n/a", copyable: true);
        (var rPip, _publicIpVal) = PopupUi.CreateDetailRow(Localizer.T("Public IP"), "n/a", copyable: true);
        Children.Add(rLip); Children.Add(rPip);

        Children.Add(_procs);
    }

    public void Refresh(TelemetryHub hub)
    {
        var mod = hub.Store.Current.GetModule(ModuleType.Network);
        var net = hub.Network;
        var active = net.ActiveAdapter;

        var cUp = ThemeManager.ResolveColor(mod.SecondaryColor);
        var cDown = ThemeManager.ResolveColor(mod.PrimaryColor);

        _upSpeedVal.Text = Units.FormatSpeed(net.UploadBytesPerSec, mod.SpeedBase, mod.SpeedUnit);
        _downSpeedVal.Text = Units.FormatSpeed(net.DownloadBytesPerSec, mod.SpeedBase, mod.SpeedUnit);
        _upSpeedVal.Foreground = new SolidColorBrush(cUp);
        _downSpeedVal.Foreground = new SolidColorBrush(cDown);

        _statusVal.Text = net.IsInternetConnected ? Localizer.T("Connected") : Localizer.T("Disconnected");
        _statusVal.Foreground = new SolidColorBrush(net.IsInternetConnected ? Color.FromRgb(48, 209, 88) : Color.FromRgb(255, 69, 58));
        _latencyVal.Text = net.LatencyMs.HasValue ? $"{net.LatencyMs.Value:0} ms" : "n/a";
        _jitterVal.Text = net.JitterMs.HasValue ? $"{net.JitterMs.Value:0.0} ms" : "n/a";

        _bwChart.UploadColor = cUp;
        _bwChart.DownloadColor = cDown;
        _bwChart.ReverseOrder = mod.ReverseOrder;
        _bwChart.Scale = mod.ChartScale;
        _bwChart.FixedScale = mod.ChartFixedScale;
        _bwChart.SpeedFormatter = v => Units.FormatSpeed((long)v, mod.SpeedBase, mod.SpeedUnit);
        _bwChart.Update(hub.NetworkBandwidthHistory);

        _connGrid.Update(hub.NetworkConnectivityHistory);

        _totalUpVal.Text = Units.FormatBytes(net.TotalUploadBytes, false);
        _totalDownVal.Text = Units.FormatBytes(net.TotalDownloadBytes, false);

        _ifaceVal.Text = active is not null ? $"{active.Name} ({active.TypeName})" : "n/a";
        _ifaceStatusVal.Text = active is { IsUp: true } ? Localizer.T("Connected") : Localizer.T("Disconnected");
        _ssidVal.Text = active is { IsWifi: true, WifiSsid: not null } ? $"{active.WifiSsid} ({active.WifiSignal})" : "—";
        _macVal.Text = !string.IsNullOrEmpty(active?.MacAddress) ? active.MacAddress : "n/a";
        _linkVal.Text = active is not null ? Units.FormatLinkSpeed(active.LinkSpeedBitsPerSec) : "n/a";
        _dnsVal.Text = active is { DnsServers.Count: > 0 } ? string.Join(", ", active.DnsServers) : "n/a";

        _localIpVal.Text = !string.IsNullOrEmpty(active?.LocalIpv4) ? active.LocalIpv4 : "n/a";
        if (mod.ShowPublicIp)
        {
            var cc = !string.IsNullOrEmpty(net.PublicCountryCode) ? $" ({net.PublicCountryCode.ToUpperInvariant()})" : "";
            _publicIpVal.Text = !string.IsNullOrEmpty(net.PublicIpv4)
                ? $"{net.PublicIpv4}{cc}"
                : "n/a";
        }
        else
        {
            _publicIpVal.Text = Localizer.T("Disabled");
        }

        _procs.Visibility = mod.TopProcessesCount > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (mod.TopProcessesCount > 0) _procs.Update(net.TopProcesses);
    }

    public void ApplyTheme() => _bwChart.InvalidateVisual();
}
