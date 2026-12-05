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
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;

namespace Stats.App.Views.Popups;

public sealed class SensorsPopupView : StackPanel, IPopupContent
{
    public ModuleType Module => ModuleType.Sensors;

    private readonly HashSet<string> _expandedSensors = [];
    private TelemetryHub? _lastHub;

    public void Refresh(TelemetryHub hub)
    {
        _lastHub = hub;
        Rebuild(hub);
    }

    private void Rebuild(TelemetryHub hub)
    {
        Children.Clear();
        var pal = ThemeManager.Current;
        var s = hub.Store.Current;
        var mod = s.GetModule(ModuleType.Sensors);
        var snap = hub.Sensors;

        if (snap.Fans.Count == 0 && snap.Sensors.Count == 0)
        {
            Children.Add(new TextBlock
            {
                Text = "No hardware sensors detected.\nRun Stats as Administrator for full motherboard/CPU/GPU sensor access.",
                TextWrapping = TextWrapping.Wrap,
                FontFamily = VectorIcons.UiFont,
                FontSize = 13,
                Foreground = pal.SecondaryTextBrush,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(10, 20, 10, 20)
            });
            return;
        }

        var visibleFans = snap.Fans.Where(f => !mod.HiddenSensorKeys.Contains(f.Key)).ToList();
        if (visibleFans.Count > 0)
        {
            Children.Add(PopupUi.CreateSectionSeparator(Localizer.T("Fans")));
            foreach (var fan in visibleFans)
            {
                var fanCard = new Border
                {
                    Background = pal.CardBgBrush,
                    BorderBrush = pal.BorderBrush,
                    BorderThickness = new Thickness(0.8),
                    CornerRadius = new CornerRadius(7),
                    Padding = new Thickness(9, 6, 9, 7),
                    Margin = new Thickness(0, 0, 0, 5)
                };
                var sp = new StackPanel();
                var valStr = mod.FanDisplayMode == FanDisplayMode.Percentage && fan.NormalizedPercent.HasValue
                    ? $"{fan.NormalizedPercent.Value * 100:0}%"
                    : $"{fan.Value:0} RPM";
                var (row, _) = PopupUi.CreateDetailRow(fan.Name, valStr);
                var bar = new BarChartControl { Height = 6, Margin = new Thickness(2, 4, 2, 0) };
                bar.Update((fan.NormalizedPercent ?? Math.Clamp(fan.Value / 3000.0, 0, 1), Color.FromRgb(10, 132, 255)));
                sp.Children.Add(row);
                sp.Children.Add(bar);
                fanCard.Child = sp;
                Children.Add(fanCard);
            }
        }

        SensorCategory[] order =
        [
            SensorCategory.Temperature,
            SensorCategory.Power,
            SensorCategory.Voltage,
            SensorCategory.Current,
            SensorCategory.Clock
        ];

        foreach (var cat in order)
        {
            var items = snap.Sensors
                .Where(x => x.Category == cat && !mod.HiddenSensorKeys.Contains(x.Key))
                .Take(16)
                .ToList();
            if (items.Count == 0) continue;

            Children.Add(PopupUi.CreateSectionSeparator(Localizer.T(cat.ToString())));

            foreach (var sensor in items)
            {
                var key = sensor.Key;
                var valStr = cat switch
                {
                    SensorCategory.Temperature => Units.FormatTemperature(sensor.Value, s.TemperatureUnit),
                    SensorCategory.Voltage => $"{sensor.Value:0.00} V",
                    SensorCategory.Power => $"{sensor.Value:0.0} W",
                    SensorCategory.Current => $"{sensor.Value:0.00} A",
                    SensorCategory.Clock => Units.FormatFrequency(sensor.Value),
                    _ => $"{sensor.Value:0.0} {sensor.Unit}"
                };

                var wrapper = new Border
                {
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(4, 1, 4, 1),
                    Background = _expandedSensors.Contains(key) ? pal.CardBgBrush : Brushes.Transparent,
                    Cursor = Cursors.Hand
                };
                var sp = new StackPanel();
                var (row, valTb) = PopupUi.CreateDetailRow(sensor.Name, valStr);
                if (cat == SensorCategory.Temperature)
                {
                    valTb.Foreground = sensor.Value >= 85
                        ? new SolidColorBrush(Color.FromRgb(255, 69, 58))
                        : sensor.Value >= 70
                            ? new SolidColorBrush(Color.FromRgb(255, 159, 10))
                            : pal.PrimaryTextBrush;
                }
                sp.Children.Add(row);

                if (_expandedSensors.Contains(key) && hub.SensorHistories.TryGetValue(key, out var hist))
                {
                    var chart = new LineChartControl
                    {
                        Height = 60,
                        Margin = new Thickness(0, 4, 0, 4),
                        Scale = ScaleMode.Linear,
                        StrokeColor = cat == SensorCategory.Temperature ? Color.FromRgb(255, 159, 10) : pal.AccentColor,
                        ValueFormatter = v => cat == SensorCategory.Temperature
                            ? Units.FormatTemperature(v, s.TemperatureUnit)
                            : $"{v:0.0} {sensor.Unit}"
                    };
                    chart.Update(hist);
                    sp.Children.Add(chart);
                }

                wrapper.Child = sp;
                wrapper.MouseLeftButtonUp += (_, _) =>
                {
                    if (!_expandedSensors.Add(key)) _expandedSensors.Remove(key);
                    if (_lastHub is not null) Rebuild(_lastHub);
                };
                Children.Add(wrapper);
            }
        }
    }

    public void ApplyTheme()
    {
        if (_lastHub is not null) Rebuild(_lastHub);
    }
}

public sealed class BatteryPopupView : StackPanel, IPopupContent
{
    public ModuleType Module => ModuleType.Battery;

    private readonly BatteryVisualControl _batVisual = new() { Width = 120, Height = 58 };
    private readonly TextBlock _levelVal, _statusVal;
    private readonly BatteryChartControl _chart = new() { Height = 80 };
    private readonly TextBlock _sourceVal, _timeVal;
    private readonly TextBlock _maxCapVal, _designCapVal, _healthVal, _cyclesVal, _tempVal, _powerVal, _voltVal, _currVal;
    private readonly BarChartControl _healthBar = new() { Height = 8, Margin = new Thickness(0, 5, 0, 7) };
    private readonly Border _noBatteryBanner;
    private readonly StackPanel _contentPanel = new();

    public BatteryPopupView()
    {
        var pal = ThemeManager.Current;
        var noBatStack = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        noBatStack.Children.Add(VectorIcons.Create(IconKind.Battery, 18, pal.SecondaryTextBrush, 1.8));
        noBatStack.Children.Add(new TextBlock
        {
            Text = Localizer.T("No battery detected"),
            FontFamily = VectorIcons.UiFont,
            FontSize = 13.5,
            Foreground = pal.SecondaryTextBrush,
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        });
        _noBatteryBanner = new Border
        {
            Background = pal.CardBgBrush,
            BorderBrush = pal.BorderBrush,
            BorderThickness = new Thickness(0.8),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14),
            Margin = new Thickness(0, 10, 0, 10),
            Visibility = Visibility.Collapsed,
            Child = noBatStack
        };
        Children.Add(_noBatteryBanner);

        var dash = new Grid { Height = 114, Margin = new Thickness(0, 2, 0, 2) };
        dash.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        dash.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        Grid.SetColumn(_batVisual, 0);
        dash.Children.Add(_batVisual);

        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        _levelVal = new TextBlock
        {
            Text = "—",
            FontFamily = VectorIcons.DisplayFont,
            FontSize = 28,
            FontWeight = FontWeights.SemiBold,
            Foreground = pal.PrimaryTextBrush,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        _statusVal = new TextBlock
        {
            Text = Localizer.T("Unknown"),
            FontFamily = VectorIcons.UiFont,
            FontSize = 12.5,
            Foreground = pal.SecondaryTextBrush,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        info.Children.Add(_levelVal);
        info.Children.Add(_statusVal);
        Grid.SetColumn(info, 1);
        dash.Children.Add(info);
        _contentPanel.Children.Add(dash);

        _contentPanel.Children.Add(PopupUi.CreateSectionSeparator(Localizer.T("Usage history")));
        _contentPanel.Children.Add(_chart);

        _contentPanel.Children.Add(PopupUi.CreateSectionSeparator(Localizer.T("Details")));
        (var rSrc, _sourceVal) = PopupUi.CreateDetailRow(Localizer.T("Source"), Localizer.T("AC Power"));
        (var rTim, _timeVal) = PopupUi.CreateDetailRow(Localizer.T("Time remaining"), "n/a");
        _contentPanel.Children.Add(rSrc);
        _contentPanel.Children.Add(rTim);

        _contentPanel.Children.Add(PopupUi.CreateSectionSeparator(Localizer.T("Battery")));
        (var rMax, _maxCapVal) = PopupUi.CreateDetailRow(Localizer.T("Max capacity"), "n/a");
        (var rDes, _designCapVal) = PopupUi.CreateDetailRow(Localizer.T("Designed capacity"), "n/a");
        _contentPanel.Children.Add(rMax);
        _contentPanel.Children.Add(rDes);
        _contentPanel.Children.Add(_healthBar);

        (var rHlt, _healthVal) = PopupUi.CreateDetailRow(Localizer.T("Health"), "n/a");
        (var rCyc, _cyclesVal) = PopupUi.CreateDetailRow(Localizer.T("Cycles"), "n/a");
        (var rTmp, _tempVal) = PopupUi.CreateDetailRow(Localizer.T("Temperature"), "n/a");
        (var rPwr, _powerVal) = PopupUi.CreateDetailRow(Localizer.T("Power"), "n/a");
        (var rVlt, _voltVal) = PopupUi.CreateDetailRow(Localizer.T("Voltage"), "n/a");
        (var rCur, _currVal) = PopupUi.CreateDetailRow(Localizer.T("Current"), "n/a");
        _contentPanel.Children.Add(rHlt); _contentPanel.Children.Add(rCyc);
        _contentPanel.Children.Add(rTmp); _contentPanel.Children.Add(rPwr);
        _contentPanel.Children.Add(rVlt); _contentPanel.Children.Add(rCur);

        Children.Add(_contentPanel);
    }

    public void Refresh(TelemetryHub hub)
    {
        var s = hub.Store.Current;
        var mod = s.GetModule(ModuleType.Battery);
        var b = hub.Battery;

        _noBatteryBanner.Visibility = b.IsPresent ? Visibility.Collapsed : Visibility.Visible;
        _contentPanel.Visibility = b.IsPresent ? Visibility.Visible : Visibility.Collapsed;
        if (!b.IsPresent) return;

        _batVisual.Update(b.Level, b.IsCharging);
        _levelVal.Text = $"{Math.Round(b.Level * 100):0}%";
        _statusVal.Text = b.IsCharged ? Localizer.T("Fully charged")
            : b.IsCharging ? Localizer.T("Charging")
            : Localizer.T("Discharging");

        _chart.Update(hub.BatteryHistory);
        _sourceVal.Text = Localizer.T(b.PowerSource);
        _timeVal.Text = Units.FormatMinutes(b.TimeRemainingMinutes, mod.LongTimeFormat);

        _maxCapVal.Text = b.FullChargedCapacityMWh.HasValue ? $"{b.FullChargedCapacityMWh.Value:0} mWh" : "n/a";
        _designCapVal.Text = b.DesignCapacityMWh.HasValue ? $"{b.DesignCapacityMWh.Value:0} mWh" : "n/a";
        var hPct = b.HealthPercent ?? 100;
        _healthBar.Update((Math.Clamp(hPct / 100.0, 0, 1), hPct >= 80 ? Color.FromRgb(48, 209, 88) : Color.FromRgb(255, 159, 10)));
        _healthVal.Text = b.HealthPercent.HasValue ? $"{b.HealthPercent.Value:0}%" : "n/a";
        _cyclesVal.Text = b.CycleCount.HasValue ? b.CycleCount.Value.ToString() : "n/a";
        _tempVal.Text = b.TemperatureC.HasValue ? Units.FormatTemperature(b.TemperatureC.Value, s.TemperatureUnit) : "n/a";
        _powerVal.Text = b.PowerWatts.HasValue ? $"{b.PowerWatts.Value:0.0} W" : "n/a";
        _voltVal.Text = b.VoltageV.HasValue ? $"{b.VoltageV.Value:0.00} V" : "n/a";
        _currVal.Text = b.CurrentAmps.HasValue ? $"{b.CurrentAmps.Value:0.00} A" : "n/a";
    }

    public void ApplyTheme() => _batVisual.InvalidateVisual();
}

public sealed class BluetoothPopupView : StackPanel, IPopupContent
{
    public ModuleType Module => ModuleType.Bluetooth;

    public void Refresh(TelemetryHub hub)
    {
        Children.Clear();
        var pal = ThemeManager.Current;
        var devices = hub.Bluetooth.Devices;

        if (devices.Count == 0)
        {
            Children.Add(new TextBlock
            {
                Text = Localizer.T("No Bluetooth devices are available"),
                FontFamily = VectorIcons.UiFont,
                FontSize = 13,
                Foreground = pal.SecondaryTextBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 18, 0, 18)
            });
            return;
        }

        foreach (var dev in devices)
        {
            var card = new Border
            {
                Background = pal.CardBgBrush,
                BorderBrush = pal.BorderBrush,
                BorderThickness = new Thickness(0.8),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 0, 0, 6),
                ToolTip = string.IsNullOrWhiteSpace(dev.Address) ? dev.Id : dev.Address
            };
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var ico = VectorIcons.Create(IconKind.Bluetooth, 15, pal.AccentBrush, 1.8);
            Grid.SetColumn(ico, 0);

            var nameTb = new TextBlock
            {
                Text = dev.Name,
                FontFamily = VectorIcons.UiFont,
                FontSize = 13.5,
                Foreground = pal.PrimaryTextBrush,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };

            var badgeText = dev.BatteryPercent.HasValue ? $"{dev.BatteryPercent}%" : Localizer.T("Connected");
            var badgeColor = dev.BatteryPercent.HasValue
                ? (dev.BatteryPercent <= 20 ? Color.FromRgb(255, 69, 58) : Color.FromRgb(48, 209, 88))
                : pal.SecondaryText;

            var valTb = new TextBlock
            {
                Text = badgeText,
                FontFamily = VectorIcons.UiFont,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(badgeColor),
                VerticalAlignment = VerticalAlignment.Center
            };

            Grid.SetColumn(nameTb, 1);
            Grid.SetColumn(valTb, 2);
            grid.Children.Add(ico);
            grid.Children.Add(nameTb);
            grid.Children.Add(valTb);
            card.Child = grid;
            Children.Add(card);
        }
    }

    public void ApplyTheme() { }
}

public sealed class ClockPopupView : StackPanel, IPopupContent
{
    public ModuleType Module => ModuleType.Clock;

    private readonly CalendarControl _calendar = new();
    private readonly StackPanel _clocksList = new();
    private readonly UIElement _clocksSep;

    public ClockPopupView()
    {
        _calendar.DateClicked += dt =>
        {
            try { Clipboard.SetText(dt.ToString("yyyy-MM-dd")); } catch { }
        };
        Children.Add(_calendar);
        _clocksSep = PopupUi.CreateSectionSeparator(Localizer.T("Clocks"));
        Children.Add(_clocksSep);
        Children.Add(_clocksList);
    }

    public void Refresh(TelemetryHub hub)
    {
        var pal = ThemeManager.Current;
        var mod = hub.Store.Current.GetModule(ModuleType.Clock);

        _calendar.Visibility = mod.ShowCalendar ? Visibility.Visible : Visibility.Collapsed;
        _calendar.SetShowWeekNumbers(mod.ShowWeekNumbers);

        var clocks = hub.Clock.Clocks.Where(c => c.ShowInPopup).ToList();
        _clocksSep.Visibility = clocks.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        _clocksList.Children.Clear();

        foreach (var c in clocks)
        {
            DateTime targetNow;
            try
            {
                var tz = TimeZoneInfo.FindSystemTimeZoneById(c.TimeZoneId);
                targetNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
            }
            catch
            {
                targetNow = DateTime.Now;
            }

            var card = new Border
            {
                Background = pal.CardBgBrush,
                BorderBrush = pal.BorderBrush,
                BorderThickness = new Thickness(0.8),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 0, 0, 6)
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var face = new AnalogClockFaceControl();
            face.Update(targetNow);
            Grid.SetColumn(face, 0);

            var leftInfo = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 6, 0) };
            leftInfo.Children.Add(new TextBlock { Text = c.Name, FontFamily = VectorIcons.UiFont, FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = pal.PrimaryTextBrush });
            leftInfo.Children.Add(new TextBlock { Text = $"{c.FormattedDate} · {c.OffsetLabel}", FontFamily = VectorIcons.UiFont, FontSize = 11.5, Foreground = pal.SecondaryTextBrush, Margin = new Thickness(0, 1, 0, 0) });
            Grid.SetColumn(leftInfo, 1);

            var timeTb = new TextBlock
            {
                Text = c.FormattedTime,
                FontFamily = VectorIcons.DisplayFont,
                FontSize = 16.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = pal.PrimaryTextBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(timeTb, 2);

            grid.Children.Add(face);
            grid.Children.Add(leftInfo);
            grid.Children.Add(timeTb);
            card.Child = grid;
            _clocksList.Children.Add(card);
        }
    }

    public void ApplyTheme() => _calendar.RenderMonth();
}

public sealed class CombinedPortalPopupView : StackPanel, IPopupContent
{
    public ModuleType Module => ModuleType.Combined;

    public event Action<ModuleType>? ModuleSettingsClicked;

    public void Refresh(TelemetryHub hub)
    {
        Children.Clear();
        var s = hub.Store.Current;
        var pal = ThemeManager.Current;

        var enabled = ModuleCatalog.All
            .Where(d => s.GetModule(d.Type).Enabled)
            .OrderBy(d => s.GetModule(d.Type).Position)
            .ToList();

        if (enabled.Count == 0)
        {
            Children.Add(new TextBlock
            {
                Text = "No active modules enabled.",
                FontFamily = VectorIcons.UiFont,
                FontSize = 13,
                Foreground = pal.SecondaryTextBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 18, 0, 18)
            });
            return;
        }

        foreach (var desc in enabled)
        {
            UIElement? body = desc.Type switch
            {
                ModuleType.Cpu => BuildCpuPortal(hub),
                ModuleType.Gpu => BuildGpuPortal(hub),
                ModuleType.Ram => BuildRamPortal(hub),
                ModuleType.Disk => BuildDiskPortal(hub),
                ModuleType.Network => BuildNetworkPortal(hub),
                ModuleType.Battery when hub.Battery.IsPresent => BuildBatteryPortal(hub),
                ModuleType.Sensors => BuildSensorsPortal(hub),
                ModuleType.Bluetooth => BuildBluetoothPortal(hub),
                ModuleType.Clock => BuildClockPortal(hub),
                _ => null
            };
            if (body is null) continue;

            var card = new Border
            {
                Background = pal.CardBgBrush,
                BorderBrush = pal.BorderBrush,
                BorderThickness = new Thickness(0.8),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(10, 7, 10, 9),
                Margin = new Thickness(0, 0, 0, 8)
            };

            var sp = new StackPanel();
            var hdr = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            var gear = PopupUi.CreateMiniIconButton(IconKind.Settings, Localizer.T("Open module settings"), () => ModuleSettingsClicked?.Invoke(desc.Type));
            DockPanel.SetDock(gear, Dock.Right);
            hdr.Children.Add(gear);

            var titleStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            titleStack.Children.Add(VectorIcons.Create(VectorIcons.ForModule(desc.Type), 14, pal.SecondaryTextBrush, 1.8));
            titleStack.Children.Add(new TextBlock
            {
                Text = Localizer.T(desc.DefaultTitle),
                FontFamily = VectorIcons.UiFont,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = pal.SecondaryTextBrush,
                Margin = new Thickness(6, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            hdr.Children.Add(titleStack);

            sp.Children.Add(hdr);
            sp.Children.Add(body);
            card.Child = sp;
            Children.Add(card);
        }
    }

    private static UIElement BuildCpuPortal(TelemetryHub hub)
    {
        var cpu = hub.Cpu;
        var sp = new StackPanel();
        var top = new Grid();
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var pie = new PieChartControl { Width = 68, Height = 68, LineWidth = 7 };
        pie.Update(cpu.TotalUsage, [(cpu.SystemUsage, Color.FromRgb(255, 69, 58)), (cpu.UserUsage, Color.FromRgb(10, 132, 255))]);
        Grid.SetColumn(pie, 0);

        var stats = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        stats.Children.Add(PopupUi.CreateDetailRow(Localizer.T("Usage"), $"{cpu.TotalUsage * 100:0}%").Row);
        stats.Children.Add(PopupUi.CreateDetailRow(Localizer.T("Idle"), $"{cpu.IdleUsage * 100:0}%").Row);
        if (cpu.TemperatureC.HasValue)
            stats.Children.Add(PopupUi.CreateDetailRow(Localizer.T("Temperature"), Units.FormatTemperature(cpu.TemperatureC.Value, hub.Store.Current.TemperatureUnit)).Row);
        Grid.SetColumn(stats, 1);

        top.Children.Add(pie);
        top.Children.Add(stats);
        sp.Children.Add(top);

        if (cpu.UsagePerCore.Length > 0)
        {
            var cols = new ColumnChartControl { Height = 34, Margin = new Thickness(0, 7, 0, 0) };
            cols.Update(cpu.UsagePerCore);
            sp.Children.Add(cols);
        }
        return sp;
    }

    private static UIElement BuildGpuPortal(TelemetryHub hub)
    {
        var gpu = hub.Gpu.ActiveGpu;
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var pie = new PieChartControl { Width = 68, Height = 68, LineWidth = 7 };
        pie.Update(gpu?.Utilization ?? 0, [(gpu?.Utilization ?? 0, Color.FromRgb(10, 132, 255))]);
        Grid.SetColumn(pie, 0);

        var stats = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        stats.Children.Add(PopupUi.CreateDetailRow(Localizer.T("Usage"), $"{(gpu?.Utilization ?? 0) * 100:0}%").Row);
        stats.Children.Add(PopupUi.CreateDetailRow(Localizer.T("Temperature"), gpu?.TemperatureC is not null ? Units.FormatTemperature(gpu.TemperatureC.Value, hub.Store.Current.TemperatureUnit) : "n/a").Row);
        stats.Children.Add(PopupUi.CreateDetailRow(Localizer.T("Power"), gpu?.PowerWatts is not null ? $"{gpu.PowerWatts:0} W" : "n/a").Row);
        Grid.SetColumn(stats, 1);

        grid.Children.Add(pie);
        grid.Children.Add(stats);
        return grid;
    }

    private static UIElement BuildRamPortal(TelemetryHub hub)
    {
        var ram = hub.Ram;
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var pie = new PieChartControl { Width = 68, Height = 68, LineWidth = 7 };
        double t = Math.Max(1, ram.TotalBytes);
        pie.Update(ram.UsageRatio, [(ram.AppBytes / t, Color.FromRgb(10, 132, 255)), (ram.KernelWiredBytes / t, Color.FromRgb(255, 159, 10))]);
        Grid.SetColumn(pie, 0);

        var stats = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        stats.Children.Add(PopupUi.CreateDetailRow(Localizer.T("Used"), Units.FormatBytes(ram.UsedBytes)).Row);
        stats.Children.Add(PopupUi.CreateDetailRow(Localizer.T("Free"), Units.FormatBytes(ram.FreeBytes)).Row);
        stats.Children.Add(PopupUi.CreateDetailRow(Localizer.T("Pressure"), Localizer.T(ram.PressureLevel.ToString())).Row);
        Grid.SetColumn(stats, 1);

        grid.Children.Add(pie);
        grid.Children.Add(stats);
        return grid;
    }

    private static UIElement BuildDiskPortal(TelemetryHub hub)
    {
        var d = hub.Disk.PrimaryDrive;
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var pie = new PieChartControl { Width = 68, Height = 68, LineWidth = 7 };
        pie.Update(d?.UsageRatio ?? 0, [(d?.UsageRatio ?? 0, Color.FromRgb(10, 132, 255))]);
        Grid.SetColumn(pie, 0);

        var stats = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        stats.Children.Add(PopupUi.CreateDetailRow(Localizer.T("Used"), d is not null ? Units.FormatBytes(d.UsedBytes, false) : "n/a").Row);
        stats.Children.Add(PopupUi.CreateDetailRow(Localizer.T("Free"), d is not null ? Units.FormatBytes(d.FreeBytes, false) : "n/a").Row);
        stats.Children.Add(PopupUi.CreateDetailRow("R / W", $"{Units.FormatSpeed(hub.Disk.TotalReadBytesPerSec)} / {Units.FormatSpeed(hub.Disk.TotalWriteBytesPerSec)}").Row);
        Grid.SetColumn(stats, 1);

        grid.Children.Add(pie);
        grid.Children.Add(stats);
        return grid;
    }

    private static UIElement BuildNetworkPortal(TelemetryHub hub)
    {
        var net = hub.Network;
        var mod = hub.Store.Current.GetModule(ModuleType.Network);
        var sp = new StackPanel();
        sp.Children.Add(PopupUi.CreateDetailRow(Localizer.T("Uploading"), Units.FormatSpeed(net.UploadBytesPerSec, mod.SpeedBase, mod.SpeedUnit), Color.FromRgb(255, 69, 58)).Row);
        sp.Children.Add(PopupUi.CreateDetailRow(Localizer.T("Downloading"), Units.FormatSpeed(net.DownloadBytesPerSec, mod.SpeedBase, mod.SpeedUnit), Color.FromRgb(10, 132, 255)).Row);
        if (!string.IsNullOrEmpty(net.ActiveAdapter?.LocalIpv4))
            sp.Children.Add(PopupUi.CreateDetailRow(Localizer.T("Local IP"), net.ActiveAdapter.LocalIpv4, copyable: true).Row);
        if (mod.ShowPublicIp && !string.IsNullOrEmpty(net.PublicIpv4))
            sp.Children.Add(PopupUi.CreateDetailRow(Localizer.T("Public IP"), net.PublicIpv4, copyable: true).Row);
        return sp;
    }

    private static UIElement BuildBatteryPortal(TelemetryHub hub)
    {
        var b = hub.Battery;
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var vis = new BatteryVisualControl { Width = 62, Height = 30 };
        vis.Update(b.Level, b.IsCharging);
        Grid.SetColumn(vis, 0);

        var stats = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        stats.Children.Add(PopupUi.CreateDetailRow(Localizer.T("Battery"), $"{Math.Round(b.Level * 100):0}%").Row);
        stats.Children.Add(PopupUi.CreateDetailRow(Localizer.T("Source"), Localizer.T(b.PowerSource)).Row);
        Grid.SetColumn(stats, 1);

        grid.Children.Add(vis);
        grid.Children.Add(stats);
        return grid;
    }

    private static UIElement BuildSensorsPortal(TelemetryHub hub)
    {
        var sp = new StackPanel();
        var top = hub.Sensors.Sensors.Where(x => x.Category == SensorCategory.Temperature).Take(3).ToList();
        foreach (var item in top)
            sp.Children.Add(PopupUi.CreateDetailRow(item.Name, Units.FormatTemperature(item.Value, hub.Store.Current.TemperatureUnit)).Row);
        var fan = hub.Sensors.Fans.FirstOrDefault();
        if (fan is not null)
            sp.Children.Add(PopupUi.CreateDetailRow(fan.Name, $"{fan.Value:0} RPM").Row);
        return sp;
    }

    private static UIElement BuildBluetoothPortal(TelemetryHub hub)
    {
        var sp = new StackPanel();
        foreach (var d in hub.Bluetooth.Devices.Take(3))
            sp.Children.Add(PopupUi.CreateDetailRow(d.Name, d.BatteryPercent.HasValue ? $"{d.BatteryPercent}%" : Localizer.T("Connected")).Row);
        return sp;
    }

    private static UIElement BuildClockPortal(TelemetryHub hub)
    {
        var sp = new StackPanel();
        foreach (var c in hub.Clock.Clocks.Where(x => x.ShowInPopup).Take(3))
            sp.Children.Add(PopupUi.CreateDetailRow(c.Name, $"{c.FormattedTime} ({c.OffsetLabel})").Row);
        return sp;
    }

    public void ApplyTheme() { }
}
