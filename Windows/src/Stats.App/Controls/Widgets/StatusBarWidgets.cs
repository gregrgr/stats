using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Stats.App.Controls.Charts;
using Stats.App.Resources;
using Stats.App.Services;
using Stats.Core.Helpers;
using Stats.Core.Models;
using Stats.Core.Settings;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;

namespace Stats.App.Controls.Widgets;

public abstract class StatusWidgetBase : FrameworkElement
{
    public ModuleType Module { get; }
    public WidgetType WidgetType { get; }

    protected StatusWidgetBase(ModuleType module, WidgetType widgetType)
    {
        Module = module;
        WidgetType = widgetType;
        Height = 30;
        VerticalAlignment = VerticalAlignment.Center;
        SnapsToDevicePixels = false;
    }

    public abstract void Refresh(TelemetryHub hub, AppSettings settings);

    protected static FormattedText MakeText(string text, double size, FontWeight weight, Brush brush)
    {
        return new FormattedText(
            text ?? "",
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface(VectorIcons.UiFont, FontStyles.Normal, weight, FontStretches.Normal),
            size,
            brush,
            1.0);
    }
}

public sealed class MiniWidget : StatusWidgetBase
{
    private string _title = "";
    private string _value = "0%";
    private Color _valueColor;
    private bool _showLabel = true;

    public MiniWidget(ModuleType module) : base(module, WidgetType.Mini)
    {
        Width = 42;
    }

    public override void Refresh(TelemetryHub hub, AppSettings settings)
    {
        var cfg = settings.GetModule(Module);
        var wcfg = cfg.GetOrCreateWidgetConfig(WidgetType.Mini);
        _showLabel = wcfg.ShowLabel;

        double? util = null;
        RamPressureLevel? pressure = null;
        bool reverseUtil = false;

        switch (Module)
        {
            case ModuleType.Cpu:
                _title = "CPU";
                util = hub.Cpu.TotalUsage;
                _value = $"{Math.Round(hub.Cpu.TotalUsage * 100):0}%";
                break;
            case ModuleType.Gpu:
                _title = "GPU";
                util = hub.Gpu.ActiveGpu?.Utilization ?? 0;
                _value = $"{Math.Round(util.Value * 100):0}%";
                break;
            case ModuleType.Ram:
                _title = "RAM";
                util = hub.Ram.UsageRatio;
                pressure = hub.Ram.PressureLevel;
                _value = $"{Math.Round(hub.Ram.UsageRatio * 100):0}%";
                break;
            case ModuleType.Disk:
                _title = "SSD";
                util = hub.Disk.PrimaryDrive?.UsageRatio ?? 0;
                _value = $"{Math.Round(util.Value * 100):0}%";
                break;
            case ModuleType.Battery:
                _title = "BAT";
                util = hub.Battery.IsPresent ? hub.Battery.Level : 0;
                reverseUtil = true;
                _value = hub.Battery.IsPresent ? $"{Math.Round(hub.Battery.Level * 100):0}%" : "AC";
                break;
            case ModuleType.Sensors:
                _title = "TMP";
                var sensor = PickPrimarySensor(hub, cfg);
                if (sensor is not null)
                {
                    _value = sensor.Category == SensorCategory.Temperature
                        ? Units.FormatTemperature(sensor.Value, settings.TemperatureUnit)
                        : $"{sensor.Value:0}{sensor.Unit}";
                    util = sensor.Category == SensorCategory.Temperature ? Math.Clamp(sensor.Value / 100.0, 0, 1) : 0.3;
                }
                else
                {
                    _value = "n/a";
                }
                break;
        }

        _valueColor = ThemeManager.ResolveColor(wcfg.ColorKey, util, pressure, reverseUtil);
        Width = Math.Max(40, _value.Length * 9.0 + 8);
        InvalidateVisual();
    }

    internal static SensorReading? PickPrimarySensor(TelemetryHub hub, ModuleSettings cfg)
    {
        if (!string.IsNullOrWhiteSpace(cfg.MiniSensorKey))
        {
            var found = hub.Sensors.Sensors.FirstOrDefault(s => s.Key == cfg.MiniSensorKey)
                        ?? hub.Sensors.Fans.FirstOrDefault(f => f.Key == cfg.MiniSensorKey);
            if (found is not null) return found;
        }
        return hub.Sensors.Sensors.FirstOrDefault(s => s.Key == "computed:cpu_hottest")
               ?? hub.Sensors.Sensors.FirstOrDefault(s => s.Category == SensorCategory.Temperature)
               ?? hub.Sensors.Sensors.FirstOrDefault();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var pal = ThemeManager.Current;
        var valBrush = new SolidColorBrush(_valueColor); valBrush.Freeze();

        if (_showLabel)
        {
            var lbl = MakeText(_title, 9.0, FontWeights.SemiBold, pal.SecondaryTextBrush);
            var val = MakeText(_value, 13.5, FontWeights.SemiBold, valBrush);
            dc.DrawText(lbl, new Point((ActualWidth - lbl.Width) / 2, 1));
            dc.DrawText(val, new Point((ActualWidth - val.Width) / 2, 11.5));
        }
        else
        {
            var val = MakeText(_value, 14.5, FontWeights.SemiBold, valBrush);
            dc.DrawText(val, new Point((ActualWidth - val.Width) / 2, (ActualHeight - val.Height) / 2));
        }
    }
}

public sealed class MiniLineChartWidget : StatusWidgetBase
{
    private DoublePoint?[] _points = [];
    private Color _color;
    private bool _gradient = true;
    private bool _frame;
    private bool _box;
    private bool _showValue;
    private string _overlayText = "";

    public MiniLineChartWidget(ModuleType module) : base(module, WidgetType.LineChart)
    {
        Width = 46;
    }

    public override void Refresh(TelemetryHub hub, AppSettings settings)
    {
        var wcfg = settings.GetModule(Module).GetOrCreateWidgetConfig(WidgetType.LineChart);
        _gradient = wcfg.GradientFill;
        _frame = wcfg.ShowFrame;
        _box = wcfg.ShowBox;
        _showValue = wcfg.ShowValueOverlay;

        LineChartData data = Module switch
        {
            ModuleType.Gpu => hub.GpuHistory,
            ModuleType.Ram => hub.RamHistory,
            _ => hub.CpuHistory
        };

        var snap = data.Snapshot();
        var take = Math.Clamp(wcfg.HistoryPoints, 30, 120);
        _points = snap.Length > take ? snap[^take..] : snap;

        double latest = Module switch
        {
            ModuleType.Gpu => hub.Gpu.ActiveGpu?.Utilization ?? 0,
            ModuleType.Ram => hub.Ram.UsageRatio,
            _ => hub.Cpu.TotalUsage
        };
        _overlayText = $"{Math.Round(latest * 100):0}%";
        _color = ThemeManager.ResolveColor(wcfg.ColorKey, latest, Module == ModuleType.Ram ? hub.Ram.PressureLevel : null);
        Width = take switch { <= 30 => 36, <= 60 => 46, <= 90 => 56, _ => 66 };
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var w = ActualWidth;
        var h = ActualHeight;
        var pal = ThemeManager.Current;
        var rect = new Rect(1, 3, w - 2, h - 6);

        if (_box)
            dc.DrawRoundedRectangle(pal.TrackBgBrush, null, rect, 4, 4);
        if (_frame)
            dc.DrawRoundedRectangle(null, new Pen(pal.BorderBrush, 1.0), rect, 4, 4);

        if (_points.Length >= 2)
        {
            var step = rect.Width / (_points.Length - 1);
            var coords = new List<Point>(_points.Length);
            for (var i = 0; i < _points.Length; i++)
            {
                if (!_points[i].HasValue) continue;
                var v = Math.Clamp(_points[i]!.Value.Value, 0, 1);
                coords.Add(new Point(rect.Left + i * step, rect.Bottom - v * rect.Height));
            }
            if (coords.Count >= 2)
            {
                var (line, fill) = LineChartControl.BuildSmoothCurve(coords, rect.Bottom);
                if (_gradient)
                {
                    var fb = new LinearGradientBrush(
                        Color.FromArgb(90, _color.R, _color.G, _color.B),
                        Color.FromArgb(10, _color.R, _color.G, _color.B),
                        new Point(0, 0), new Point(0, 1));
                    fb.Freeze();
                    dc.DrawGeometry(fb, null, fill);
                }
                var pen = new Pen(new SolidColorBrush(_color), 1.5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                pen.Freeze();
                dc.DrawGeometry(null, pen, line);
            }
        }

        if (_showValue)
        {
            var ft = MakeText(_overlayText, 10.5, FontWeights.Bold, pal.PrimaryTextBrush);
            dc.DrawText(ft, new Point((w - ft.Width) / 2, (h - ft.Height) / 2));
        }
    }
}

public sealed class MiniBarChartWidget : StatusWidgetBase
{
    private (double Value, Color Color)[] _bars = [];
    private bool _box = true;
    private bool _frame;

    public MiniBarChartWidget(ModuleType module) : base(module, WidgetType.BarChart)
    {
        Width = 18;
    }

    public override void Refresh(TelemetryHub hub, AppSettings settings)
    {
        var mod = settings.GetModule(Module);
        var wcfg = mod.GetOrCreateWidgetConfig(WidgetType.BarChart);
        _box = wcfg.ShowBox;
        _frame = wcfg.ShowFrame;

        if (Module == ModuleType.Cpu && mod.ShowPerCoreBar && hub.Cpu.UsagePerCore.Length > 0)
        {
            var cores = hub.Cpu.UsagePerCore.Take(16).ToArray();
            _bars = cores.Select(v => (v, ThemeManager.ResolveColor(wcfg.ColorKey, v))).ToArray();
            Width = Math.Clamp(cores.Length * 5.0 + 6, 22, 86);
        }
        else if (Module == ModuleType.Sensors && hub.Sensors.Fans.Count > 0)
        {
            var fans = hub.Sensors.Fans.Where(f => !f.Key.StartsWith("computed:")).Take(6).ToList();
            if (fans.Count == 0) fans = hub.Sensors.Fans.Take(2).ToList();
            _bars = fans.Select(f => (f.NormalizedPercent ?? 0, ThemeManager.ResolveColor(wcfg.ColorKey, f.NormalizedPercent ?? 0))).ToArray();
            Width = Math.Clamp(fans.Count * 7 + 8, 18, 52);
        }
        else
        {
            var val = Module switch
            {
                ModuleType.Cpu => hub.Cpu.TotalUsage,
                ModuleType.Gpu => hub.Gpu.ActiveGpu?.Utilization ?? 0,
                ModuleType.Ram => hub.Ram.UsageRatio,
                ModuleType.Disk => hub.Disk.PrimaryDrive?.UsageRatio ?? 0,
                ModuleType.Battery => hub.Battery.IsPresent ? hub.Battery.Level : 0,
                _ => 0
            };
            var c = ThemeManager.ResolveColor(wcfg.ColorKey, val, Module == ModuleType.Ram ? hub.Ram.PressureLevel : null, Module == ModuleType.Battery);
            _bars = [(val, c)];
            Width = 16;
        }

        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var w = ActualWidth;
        var h = ActualHeight;
        var pal = ThemeManager.Current;
        var outer = new Rect(1, 3, w - 2, h - 6);
        if (_frame)
            dc.DrawRoundedRectangle(null, new Pen(pal.BorderBrush, 1.0), outer, 3.5, 3.5);

        if (_bars.Length == 0) return;
        const double pad = 3;
        var gap = _bars.Length > 8 ? 1.4 : 2.2;
        var barW = Math.Max(3.0, (outer.Width - pad * 2 - gap * (_bars.Length - 1)) / _bars.Length);
        var rad = Math.Min(barW / 2, 2.0);
        var maxH = outer.Height - 2;

        for (var i = 0; i < _bars.Length; i++)
        {
            var x = outer.Left + pad + i * (barW + gap);
            if (_box)
                dc.DrawRoundedRectangle(pal.TrackBgBrush, null, new Rect(x, outer.Top + 1, barW, maxH), rad, rad);

            var fillH = Math.Max(_bars[i].Value > 0.02 ? 2.5 : 0, maxH * Math.Clamp(_bars[i].Value, 0, 1));
            if (fillH > 0)
            {
                var b = new SolidColorBrush(_bars[i].Color); b.Freeze();
                dc.DrawRoundedRectangle(b, null, new Rect(x, outer.Bottom - 1 - fillH, barW, fillH), rad, rad);
            }
        }
    }
}

public sealed class MiniPieWidget : StatusWidgetBase
{
    private (double Ratio, Color Color)[] _segments = [];

    public MiniPieWidget(ModuleType module) : base(module, WidgetType.PieChart)
    {
        Width = 26;
    }

    public override void Refresh(TelemetryHub hub, AppSettings settings)
    {
        var mod = settings.GetModule(Module);
        var wcfg = mod.GetOrCreateWidgetConfig(WidgetType.PieChart);
        var mono = wcfg.Monochrome;

        _segments = Module switch
        {
            ModuleType.Cpu => [
                (hub.Cpu.SystemUsage, mono ? ThemeManager.Current.PrimaryText : ThemeManager.ResolveColor(mod.SecondaryColor)),
                (hub.Cpu.UserUsage, mono ? Color.FromArgb(150, ThemeManager.Current.PrimaryText.R, ThemeManager.Current.PrimaryText.G, ThemeManager.Current.PrimaryText.B) : ThemeManager.ResolveColor(mod.PrimaryColor))
            ],
            ModuleType.Ram when hub.Ram.TotalBytes > 0 => [
                ((double)hub.Ram.AppBytes / hub.Ram.TotalBytes, ThemeManager.ResolveColor(mod.PrimaryColor)),
                ((double)hub.Ram.KernelWiredBytes / hub.Ram.TotalBytes, ThemeManager.ResolveColor(mod.TertiaryColor))
            ],
            ModuleType.Disk => [(hub.Disk.PrimaryDrive?.UsageRatio ?? 0, ThemeManager.ResolveColor(mod.PrimaryColor))],
            _ => [(0, ThemeManager.Current.AccentColor)]
        };
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var r = Math.Min(ActualWidth, ActualHeight) / 2 - 4.5;
        var center = new Point(ActualWidth / 2, ActualHeight / 2);
        var pal = ThemeManager.Current;
        dc.DrawEllipse(null, new Pen(pal.TrackBgBrush, 3.6), center, r, r);

        double start = -90;
        foreach (var (ratio, color) in _segments)
        {
            var sweep = Math.Clamp(ratio, 0, 1) * 359.8;
            if (sweep > 1)
            {
                PieChartControl.DrawArc(dc, center, r, start, sweep, color, 3.6);
                start += sweep;
            }
        }
    }
}

public sealed class MiniTachometerWidget : StatusWidgetBase
{
    private double _value;
    private Color _color;

    public MiniTachometerWidget(ModuleType module) : base(module, WidgetType.Tachometer)
    {
        Width = 28;
    }

    public override void Refresh(TelemetryHub hub, AppSettings settings)
    {
        var wcfg = settings.GetModule(Module).GetOrCreateWidgetConfig(WidgetType.Tachometer);
        _value = Module switch
        {
            ModuleType.Cpu => hub.Cpu.TotalUsage,
            ModuleType.Gpu => hub.Gpu.ActiveGpu?.Utilization ?? 0,
            ModuleType.Ram => hub.Ram.UsageRatio,
            _ => 0
        };
        _color = wcfg.Monochrome ? ThemeManager.Current.PrimaryText : ThemeManager.ResolveColor(SColorPalette.Utilization, _value);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var r = 10.0;
        var center = new Point(ActualWidth / 2, ActualHeight / 2 + 4.5);
        var pal = ThemeManager.Current;
        PieChartControl.DrawArc(dc, center, r, 180, 180, pal.TrackBg, 3.6);
        PieChartControl.DrawArc(dc, center, r, 180, 180 * Math.Clamp(_value, 0, 1), _color, 3.6);
    }
}

public sealed class SpeedWidget : StatusWidgetBase
{
    private string _top = "0 B/s";
    private string _bottom = "0 B/s";
    private Color _topColor;
    private Color _bottomColor;
    private SpeedPictogramMode _picto = SpeedPictogramMode.Arrows;
    private bool _twoRows = true;
    private bool _topActive;
    private bool _bottomActive;

    public SpeedWidget(ModuleType module) : base(module, WidgetType.Speed)
    {
        Width = 84;
    }

    public override void Refresh(TelemetryHub hub, AppSettings settings)
    {
        var mod = settings.GetModule(Module);
        var wcfg = mod.GetOrCreateWidgetConfig(WidgetType.Speed);
        _picto = wcfg.Pictogram;
        _twoRows = wcfg.TwoRows;

        long primaryRate, secondaryRate;
        if (Module == ModuleType.Disk)
        {
            primaryRate = hub.Disk.TotalWriteBytesPerSec;
            secondaryRate = hub.Disk.TotalReadBytesPerSec;
        }
        else
        {
            primaryRate = hub.Network.UploadBytesPerSec;
            secondaryRate = hub.Network.DownloadBytesPerSec;
        }

        var rev = mod.ReverseOrder || wcfg.ReverseOrder;
        var topRate = rev ? secondaryRate : primaryRate;
        var botRate = rev ? primaryRate : secondaryRate;

        _top = Units.FormatSpeed(topRate, mod.SpeedBase, mod.SpeedUnit, wcfg.ShowUnits);
        _bottom = Units.FormatSpeed(botRate, mod.SpeedBase, mod.SpeedUnit, wcfg.ShowUnits);
        _topActive = topRate > 128;
        _bottomActive = botRate > 128;

        var cUp = ThemeManager.ResolveColor(mod.SecondaryColor);
        var cDown = ThemeManager.ResolveColor(mod.PrimaryColor);
        _topColor = rev ? cDown : cUp;
        _bottomColor = rev ? cUp : cDown;

        Width = _twoRows ? 84 : 144;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var pal = ThemeManager.Current;
        var topBrush = new SolidColorBrush(_topActive ? _topColor : Color.FromArgb(100, _topColor.R, _topColor.G, _topColor.B)); topBrush.Freeze();
        var botBrush = new SolidColorBrush(_bottomActive ? _bottomColor : Color.FromArgb(100, _bottomColor.R, _bottomColor.G, _bottomColor.B)); botBrush.Freeze();

        if (_twoRows)
        {
            DrawPictogram(dc, true, 6.5, 8.0, topBrush);
            DrawPictogram(dc, false, 6.5, 22.0, botBrush);

            var t1 = MakeText(_top, 11.2, FontWeights.SemiBold, pal.PrimaryTextBrush);
            var t2 = MakeText(_bottom, 11.2, FontWeights.SemiBold, pal.PrimaryTextBrush);
            dc.DrawText(t1, new Point(ActualWidth - t1.Width - 3, 0.5));
            dc.DrawText(t2, new Point(ActualWidth - t2.Width - 3, 14.5));
        }
        else
        {
            DrawPictogram(dc, true, 6.5, ActualHeight / 2, topBrush);
            var t1 = MakeText(_top, 11.5, FontWeights.SemiBold, pal.PrimaryTextBrush);
            dc.DrawText(t1, new Point(15, (ActualHeight - t1.Height) / 2));
            var midX = 22 + t1.Width;
            DrawPictogram(dc, false, midX + 4, ActualHeight / 2, botBrush);
            var t2 = MakeText(_bottom, 11.5, FontWeights.SemiBold, pal.PrimaryTextBrush);
            dc.DrawText(t2, new Point(midX + 13, (ActualHeight - t2.Height) / 2));
        }
    }

    private void DrawPictogram(DrawingContext dc, bool isUp, double cx, double cy, Brush brush)
    {
        if (_picto == SpeedPictogramMode.None) return;
        if (_picto == SpeedPictogramMode.Dots)
        {
            dc.DrawEllipse(brush, null, new Point(cx, cy), 3.0, 3.0);
            return;
        }
        if (_picto == SpeedPictogramMode.Chars)
        {
            var ch = isUp ? (Module == ModuleType.Disk ? "W" : "U") : (Module == ModuleType.Disk ? "R" : "D");
            var ft = MakeText(ch, 9.5, FontWeights.Bold, brush);
            dc.DrawText(ft, new Point(cx - ft.Width / 2, cy - ft.Height / 2));
            return;
        }

        // Smooth vector rounded arrow (replaces stiff Unicode ▲▼)
        var pen = new Pen(brush, 1.75) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        pen.Freeze();
        if (isUp)
        {
            dc.DrawLine(pen, new Point(cx, cy + 3.2), new Point(cx, cy - 3.2));
            dc.DrawLine(pen, new Point(cx - 2.8, cy - 0.5), new Point(cx, cy - 3.3));
            dc.DrawLine(pen, new Point(cx + 2.8, cy - 0.5), new Point(cx, cy - 3.3));
        }
        else
        {
            dc.DrawLine(pen, new Point(cx, cy - 3.2), new Point(cx, cy + 3.2));
            dc.DrawLine(pen, new Point(cx - 2.8, cy + 0.5), new Point(cx, cy + 3.3));
            dc.DrawLine(pen, new Point(cx + 2.8, cy + 0.5), new Point(cx, cy + 3.3));
        }
    }
}

public sealed class MiniNetworkChartWidget : StatusWidgetBase
{
    private DualPoint?[] _points = [];
    private Color _upColor;
    private Color _downColor;

    public MiniNetworkChartWidget(ModuleType module) : base(module, WidgetType.NetworkChart)
    {
        Width = 46;
    }

    public override void Refresh(TelemetryHub hub, AppSettings settings)
    {
        var mod = settings.GetModule(Module);
        var data = Module == ModuleType.Disk ? hub.DiskActivityHistory : hub.NetworkBandwidthHistory;
        var snap = data.Snapshot();
        _points = snap.Length > 45 ? snap[^45..] : snap;
        _upColor = ThemeManager.ResolveColor(mod.SecondaryColor);
        _downColor = ThemeManager.ResolveColor(mod.PrimaryColor);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var w = ActualWidth;
        var h = ActualHeight;
        var mid = h / 2;
        var pal = ThemeManager.Current;
        dc.DrawRoundedRectangle(pal.TrackBgBrush, null, new Rect(1, 3, w - 2, h - 6), 4, 4);
        if (_points.Length < 2) return;

        double maxVal = 1024;
        foreach (var p in _points)
        {
            if (!p.HasValue) continue;
            maxVal = Math.Max(maxVal, Math.Max(p.Value.Upload, p.Value.Download));
        }

        var step = (w - 6) / (_points.Length - 1);
        var halfH = (h - 10) / 2;
        var upPen = new Pen(new SolidColorBrush(_upColor), 1.3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; upPen.Freeze();
        var dnPen = new Pen(new SolidColorBrush(_downColor), 1.3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; dnPen.Freeze();

        for (var i = 0; i < _points.Length; i++)
        {
            if (!_points[i].HasValue) continue;
            var x = 3 + i * step;
            var uh = Math.Clamp(_points[i]!.Value.Upload / maxVal, 0, 1) * halfH;
            var dh = Math.Clamp(_points[i]!.Value.Download / maxVal, 0, 1) * halfH;
            if (uh > 0.3) dc.DrawLine(upPen, new Point(x, mid), new Point(x, mid - uh));
            if (dh > 0.3) dc.DrawLine(dnPen, new Point(x, mid), new Point(x, mid + dh));
        }
    }
}

public sealed class MemoryDualWidget : StatusWidgetBase
{
    private string _top = "F: 0G";
    private string _bottom = "U: 0G";
    private Color _color;

    public MemoryDualWidget(ModuleType module) : base(module, WidgetType.Memory)
    {
        Width = 62;
    }

    public override void Refresh(TelemetryHub hub, AppSettings settings)
    {
        var wcfg = settings.GetModule(Module).GetOrCreateWidgetConfig(WidgetType.Memory);
        long free = Module == ModuleType.Disk ? hub.Disk.PrimaryDrive?.FreeBytes ?? 0 : hub.Ram.FreeBytes;
        long used = Module == ModuleType.Disk ? hub.Disk.PrimaryDrive?.UsedBytes ?? 0 : hub.Ram.UsedBytes;
        var rev = wcfg.ReverseOrder;
        _top = rev ? $"U: {Units.FormatCompactMemory(used)}" : $"F: {Units.FormatCompactMemory(free)}";
        _bottom = rev ? $"F: {Units.FormatCompactMemory(free)}" : $"U: {Units.FormatCompactMemory(used)}";
        _color = ThemeManager.ResolveColor(wcfg.ColorKey, Module == ModuleType.Ram ? hub.Ram.UsageRatio : hub.Disk.PrimaryDrive?.UsageRatio ?? 0);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var b = new SolidColorBrush(_color); b.Freeze();
        var t1 = MakeText(_top, 10.5, FontWeights.SemiBold, b);
        var t2 = MakeText(_bottom, 10.5, FontWeights.SemiBold, b);
        dc.DrawText(t1, new Point(2, 1));
        dc.DrawText(t2, new Point(2, 14.5));
    }
}

public sealed class BatteryBarWidget : StatusWidgetBase
{
    private double _level = 1;
    private bool _charging;
    private bool _present;
    private bool _colorize = true;
    private string _sideText = "";
    private readonly bool _detailsOnly;

    public BatteryBarWidget(ModuleType module, bool detailsOnly = false)
        : base(module, detailsOnly ? WidgetType.BatteryDetails : WidgetType.Battery)
    {
        _detailsOnly = detailsOnly;
        Width = detailsOnly ? 48 : 68;
    }

    public override void Refresh(TelemetryHub hub, AppSettings settings)
    {
        var mod = settings.GetModule(ModuleType.Battery);
        var wcfg = mod.GetOrCreateWidgetConfig(WidgetType);
        _present = hub.Battery.IsPresent;
        _level = hub.Battery.Level;
        _charging = hub.Battery.IsCharging;
        _colorize = wcfg.BatteryColorize;

        var pct = _present ? $"{Math.Round(_level * 100):0}%" : "AC";
        var time = Units.FormatMinutes(hub.Battery.TimeRemainingMinutes, mod.LongTimeFormat);

        _sideText = wcfg.BatteryAdditional switch
        {
            BatteryAdditionalMode.None => _detailsOnly ? pct : "",
            BatteryAdditionalMode.Time => time,
            BatteryAdditionalMode.PercentageAndTime => hub.Battery.TimeRemainingMinutes.HasValue ? $"{pct} {time}" : pct,
            BatteryAdditionalMode.TimeAndPercentage => hub.Battery.TimeRemainingMinutes.HasValue ? $"{time} {pct}" : pct,
            _ => pct
        };

        Width = _detailsOnly
            ? Math.Max(40, _sideText.Length * 8.2 + 10)
            : 32 + (string.IsNullOrEmpty(_sideText) ? 0 : _sideText.Length * 7.8 + 8);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var pal = ThemeManager.Current;
        double textX = 3;

        if (!_detailsOnly)
        {
            const double bw = 25, bh = 14;
            var y = (ActualHeight - bh) / 2;
            dc.DrawRoundedRectangle(null, new Pen(pal.PrimaryTextBrush, 1.4), new Rect(2, y, bw, bh), 3.5, 3.5);
            dc.DrawRoundedRectangle(pal.PrimaryTextBrush, null, new Rect(bw + 3.5, y + 4, 2.2, 6), 1.0, 1.0);

            var fillColor = !_colorize ? pal.PrimaryText
                : _charging ? Color.FromRgb(48, 209, 88)
                : _level <= 0.15 ? Color.FromRgb(255, 69, 58)
                : _level <= 0.30 ? Color.FromRgb(255, 159, 10)
                : Color.FromRgb(48, 209, 88);

            var fillW = Math.Max(0, (bw - 5) * (_present ? _level : 1.0));
            if (fillW > 0.5)
            {
                var fb = new SolidColorBrush(fillColor); fb.Freeze();
                dc.DrawRoundedRectangle(fb, null, new Rect(4.5, y + 2.5, fillW, bh - 5), 1.8, 1.8);
            }
            textX = bw + 10;
        }

        if (!string.IsNullOrEmpty(_sideText))
        {
            var ft = MakeText(_sideText, 12.2, FontWeights.SemiBold, pal.PrimaryTextBrush);
            dc.DrawText(ft, new Point(textX, (ActualHeight - ft.Height) / 2));
        }
    }
}

public sealed class StackBarWidget : StatusWidgetBase
{
    private string[] _items = [];

    public StackBarWidget(ModuleType module) : base(module, WidgetType.Stack)
    {
        Width = 64;
    }

    public override void Refresh(TelemetryHub hub, AppSettings settings)
    {
        var mod = settings.GetModule(Module);
        switch (Module)
        {
            case ModuleType.Sensors:
                var picked = mod.PinnedSensorKeys.Count > 0
                    ? hub.Sensors.Sensors.Concat(hub.Sensors.Fans).Where(s => mod.PinnedSensorKeys.Contains(s.Key)).Take(4).ToList()
                    : hub.Sensors.Sensors.Where(s => s.Category == SensorCategory.Temperature).Take(2).ToList();
                _items = picked.Count > 0
                    ? picked.Select(s => s.Category == SensorCategory.Temperature
                        ? Units.FormatTemperature(s.Value, settings.TemperatureUnit)
                        : $"{s.Value:0}{s.Unit}").ToArray()
                    : ["n/a"];
                break;

            case ModuleType.Bluetooth:
                var bt = hub.Bluetooth.Devices.Where(d => d.BatteryPercent.HasValue).Take(2).ToList();
                _items = bt.Count > 0
                    ? bt.Select(d => $"{d.BatteryPercent}%").ToArray()
                    : [hub.Bluetooth.Devices.Count > 0 ? $"BT {hub.Bluetooth.Devices.Count}" : "BT"];
                break;

            case ModuleType.Clock:
                var clocks = hub.Clock.Clocks.Where(c => c.ShowInBar).Take(2).ToList();
                if (clocks.Count == 0 && hub.Clock.Clocks.Count > 0) clocks.Add(hub.Clock.Clocks[0]);
                _items = clocks.Count > 0
                    ? clocks.Select(c => c.FormattedTime).ToArray()
                    : [DateTime.Now.ToString("HH:mm:ss")];
                break;
        }

        var maxLen = _items.Length > 0 ? _items.Max(s => s.Length) : 3;
        Width = _items.Length <= 1 ? Math.Max(52, maxLen * 8.4 + 10) : Math.Max(58, maxLen * 7.6 + 10);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var pal = ThemeManager.Current;
        if (_items.Length == 1)
        {
            var t = MakeText(_items[0], 13.0, FontWeights.SemiBold, pal.PrimaryTextBrush);
            dc.DrawText(t, new Point((ActualWidth - t.Width) / 2, (ActualHeight - t.Height) / 2));
        }
        else if (_items.Length >= 2)
        {
            var t1 = MakeText(_items[0], 10.8, FontWeights.SemiBold, pal.PrimaryTextBrush);
            var t2 = MakeText(_items[1], 10.8, FontWeights.Medium, pal.SecondaryTextBrush);
            dc.DrawText(t1, new Point((ActualWidth - t1.Width) / 2, 1));
            dc.DrawText(t2, new Point((ActualWidth - t2.Width) / 2, 14.5));
        }
    }
}

public sealed class DotBarWidget : StatusWidgetBase
{
    private Color _color = Color.FromRgb(48, 209, 88);

    public DotBarWidget(ModuleType module) : base(module, WidgetType.Dot)
    {
        Width = 18;
    }

    public override void Refresh(TelemetryHub hub, AppSettings settings)
    {
        _color = Module switch
        {
            ModuleType.Network => hub.Network.IsInternetConnected ? Color.FromRgb(48, 209, 88) : Color.FromRgb(255, 69, 58),
            ModuleType.Ram => ThemeManager.ResolveColor(SColorPalette.Pressure, pressure: hub.Ram.PressureLevel),
            ModuleType.Disk => (hub.Disk.TotalReadBytesPerSec + hub.Disk.TotalWriteBytesPerSec) > 1024 * 64
                ? Color.FromRgb(10, 132, 255) : Color.FromRgb(142, 142, 147),
            _ => ThemeManager.Current.AccentColor
        };
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var glow = new SolidColorBrush(Color.FromArgb(65, _color.R, _color.G, _color.B)); glow.Freeze();
        var solid = new SolidColorBrush(_color); solid.Freeze();
        var c = new Point(ActualWidth / 2, ActualHeight / 2);
        dc.DrawEllipse(glow, null, c, 6.5, 6.5);
        dc.DrawEllipse(solid, null, c, 4.2, 4.2);
    }
}

public sealed class LabelBarWidget : StatusWidgetBase
{
    private readonly string _tag;

    public LabelBarWidget(ModuleType module) : base(module, WidgetType.Label)
    {
        _tag = module switch
        {
            ModuleType.Cpu => "CPU",
            ModuleType.Gpu => "GPU",
            ModuleType.Ram => "RAM",
            ModuleType.Disk => "SSD",
            ModuleType.Sensors => "SNS",
            ModuleType.Network => "NET",
            ModuleType.Battery => "BAT",
            ModuleType.Bluetooth => "BLE",
            ModuleType.Clock => "CLK",
            _ => "SYS"
        };
        Width = 34;
    }

    public override void Refresh(TelemetryHub hub, AppSettings settings) => InvalidateVisual();

    protected override void OnRender(DrawingContext dc)
    {
        var pal = ThemeManager.Current;
        var ft = MakeText(_tag, 10.5, FontWeights.Bold, pal.SecondaryTextBrush);
        dc.DrawRoundedRectangle(pal.TrackBgBrush, null, new Rect(1, 5, ActualWidth - 2, ActualHeight - 10), 5, 5);
        dc.DrawText(ft, new Point((ActualWidth - ft.Width) / 2, (ActualHeight - ft.Height) / 2));
    }
}

public sealed class TextTemplateBarWidget : StatusWidgetBase
{
    private string _rendered = "";

    public TextTemplateBarWidget(ModuleType module) : base(module, WidgetType.Text)
    {
        Width = 72;
    }

    public override void Refresh(TelemetryHub hub, AppSettings settings)
    {
        var wcfg = settings.GetModule(Module).GetOrCreateWidgetConfig(WidgetType.Text);
        var tpl = wcfg.TextTemplate;
        if (string.IsNullOrWhiteSpace(tpl))
        {
            tpl = Module switch
            {
                ModuleType.Cpu => "CPU $usage",
                ModuleType.Gpu => "GPU $usage",
                ModuleType.Ram => "$mem.used/$mem.total",
                ModuleType.Disk => "$disk.free/$disk.total",
                ModuleType.Network => "$download ↓ $upload ↑",
                ModuleType.Battery => "$battery.level",
                _ => "$usage"
            };
        }

        _rendered = tpl
            .Replace("$usage", Module switch
            {
                ModuleType.Cpu => $"{hub.Cpu.TotalUsage * 100:0}%",
                ModuleType.Gpu => $"{(hub.Gpu.ActiveGpu?.Utilization ?? 0) * 100:0}%",
                ModuleType.Ram => $"{hub.Ram.UsageRatio * 100:0}%",
                _ => "0%"
            })
            .Replace("$temp", hub.Cpu.TemperatureC.HasValue ? Units.FormatTemperature(hub.Cpu.TemperatureC.Value, settings.TemperatureUnit) : "n/a")
            .Replace("$mem.used", Units.FormatCompactMemory(hub.Ram.UsedBytes))
            .Replace("$mem.total", Units.FormatCompactMemory(hub.Ram.TotalBytes))
            .Replace("$mem.free", Units.FormatCompactMemory(hub.Ram.FreeBytes))
            .Replace("$disk.free", Units.FormatCompactMemory(hub.Disk.PrimaryDrive?.FreeBytes ?? 0))
            .Replace("$disk.total", Units.FormatCompactMemory(hub.Disk.PrimaryDrive?.TotalBytes ?? 0))
            .Replace("$download", Units.FormatSpeed(hub.Network.DownloadBytesPerSec))
            .Replace("$upload", Units.FormatSpeed(hub.Network.UploadBytesPerSec))
            .Replace("$battery.level", hub.Battery.IsPresent ? $"{hub.Battery.Level * 100:0}%" : "AC");

        Width = Math.Clamp(_rendered.Length * 7.8 + 12, 46, 210);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var ft = MakeText(_rendered, 12.2, FontWeights.SemiBold, ThemeManager.Current.PrimaryTextBrush);
        dc.DrawText(ft, new Point((ActualWidth - ft.Width) / 2, (ActualHeight - ft.Height) / 2));
    }
}

public sealed class IconBarWidget : StatusWidgetBase
{
    private readonly Geometry _iconGeom;
    private double _angle;
    private bool _spinning;

    public IconBarWidget(ModuleType module) : base(module, WidgetType.Icon)
    {
        Width = 26;
        _iconGeom = Geometry.Parse(VectorIcons.GetPathData(VectorIcons.ForModule(module)));
        _iconGeom.Freeze();
    }

    public override void Refresh(TelemetryHub hub, AppSettings settings)
    {
        if (Module == ModuleType.Sensors)
        {
            var wcfg = settings.GetModule(Module).GetOrCreateWidgetConfig(WidgetType.Icon);
            _spinning = wcfg.AnimateIcon && hub.Sensors.Fans.Any(f => f.Value > 0);
            if (_spinning) _angle = (_angle + 30) % 360;
        }
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var pal = ThemeManager.Current;
        var pen = new Pen(pal.PrimaryTextBrush, 1.8)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        pen.Freeze();

        const double scale = 18.0 / 24.0;
        var ox = (ActualWidth - 18) / 2;
        var oy = (ActualHeight - 18) / 2;

        dc.PushTransform(new TranslateTransform(ox, oy));
        dc.PushTransform(new ScaleTransform(scale, scale));
        if (_spinning)
        {
            dc.PushTransform(new RotateTransform(_angle, 12, 12));
            dc.DrawGeometry(null, pen, _iconGeom);
            dc.Pop();
        }
        else
        {
            dc.DrawGeometry(null, pen, _iconGeom);
        }
        dc.Pop();
        dc.Pop();
    }
}

public sealed class CombinedSummaryWidget : FrameworkElement
{
    private CombinedDisplayMode _mode = CombinedDisplayMode.MiniBars;
    private (ModuleType Type, double Value)[] _values = [];

    public CombinedSummaryWidget()
    {
        Height = 30;
        Width = 34;
    }

    public void Refresh(TelemetryHub hub, AppSettings settings)
    {
        _mode = settings.CombinedDisplay;
        var items = new List<(ModuleType, double)>();
        foreach (var desc in ModuleCatalog.All.Where(d => d.HasSummary)
                     .OrderBy(d => settings.GetModule(d.Type).Position))
        {
            if (!settings.GetModule(desc.Type).Enabled) continue;
            var val = hub.GetModuleSummaryValue(desc.Type);
            if (val.HasValue) items.Add((desc.Type, val.Value));
        }
        _values = items.ToArray();

        Width = _mode == CombinedDisplayMode.MiniBars
            ? Math.Max(32, _values.Length * 7.5 + 8)
            : 32;

        ToolTip = string.Join("\n", _values.Select(v => $"{ModuleCatalog.Get(v.Type).DefaultTitle}: {v.Value * 100:0}%"));
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var pal = ThemeManager.Current;
        var w = ActualWidth;
        var h = ActualHeight;

        if (_mode == CombinedDisplayMode.AppIcon || _values.Length == 0)
        {
            var b = pal.AccentBrush;
            dc.DrawRoundedRectangle(b, null, new Rect(6, 15, 4.5, 8.5), 2.2, 2.2);
            dc.DrawRoundedRectangle(b, null, new Rect(13.5, 6.5, 4.5, 17), 2.2, 2.2);
            dc.DrawRoundedRectangle(b, null, new Rect(21, 11, 4.5, 12.5), 2.2, 2.2);
            return;
        }

        Color ValueColor(ModuleType t, double v) =>
            (t == ModuleType.Battery ? v < 0.15 : v > 0.90) ? Color.FromRgb(255, 69, 58) : pal.PrimaryText;

        switch (_mode)
        {
            case CombinedDisplayMode.MiniBars:
                const double barH = 20;
                var totalW = _values.Length * 7.5 - 2.5;
                var startX = (w - totalW) / 2;
                var topY = (h - barH) / 2;
                for (var i = 0; i < _values.Length; i++)
                {
                    var c = ValueColor(_values[i].Type, _values[i].Value);
                    var x = startX + i * 7.5;
                    var track = new SolidColorBrush(Color.FromArgb(65, c.R, c.G, c.B)); track.Freeze();
                    var fill = new SolidColorBrush(c); fill.Freeze();
                    dc.DrawRoundedRectangle(track, null, new Rect(x, topY, 5, barH), 2.5, 2.5);
                    var fh = Math.Max(2, barH * Math.Clamp(_values[i].Value, 0, 1));
                    dc.DrawRoundedRectangle(fill, null, new Rect(x, topY + barH - fh, 5, fh), 2.5, 2.5);
                }
                break;

            case CombinedDisplayMode.ConcentricRings:
                var center = new Point(w / 2, h / 2);
                var maxD = Math.Min(24, h - 3);
                var spacing = Math.Min(3.8, maxD / Math.Max(2, _values.Length * 2));
                var lw = Math.Max(1.6, spacing - 0.7);
                for (var i = 0; i < _values.Length; i++)
                {
                    var r = (maxD - lw) / 2 - i * spacing;
                    if (r <= 2) break;
                    var c = ValueColor(_values[i].Type, _values[i].Value);
                    var trackPen = new Pen(new SolidColorBrush(Color.FromArgb(60, c.R, c.G, c.B)), lw); trackPen.Freeze();
                    dc.DrawEllipse(null, trackPen, center, r, r);
                    PieChartControl.DrawArc(dc, center, r, -90, 359.5 * Math.Clamp(_values[i].Value, 0, 1), c, lw);
                }
                break;

            case CombinedDisplayMode.ArcDial:
                var dcCenter = new Point(w / 2, h / 2);
                var rad = 10.5;
                var seg = 360.0 / _values.Length;
                var gap = _values.Length > 1 ? 26.0 : 0.0;
                for (var i = 0; i < _values.Length; i++)
                {
                    var c = ValueColor(_values[i].Type, _values[i].Value);
                    var start = -90 + i * seg + gap / 2;
                    var len = seg - gap;
                    PieChartControl.DrawArc(dc, dcCenter, rad, start, len, Color.FromArgb(65, c.R, c.G, c.B), 3.0);
                    PieChartControl.DrawArc(dc, dcCenter, rad, start, len * Math.Clamp(_values[i].Value, 0, 1), c, 3.0);
                }
                break;
        }
    }
}

public static class WidgetViewFactory
{
    public static StatusWidgetBase Create(ModuleType module, WidgetType widget) => widget switch
    {
        WidgetType.Mini => new MiniWidget(module),
        WidgetType.LineChart => new MiniLineChartWidget(module),
        WidgetType.BarChart => new MiniBarChartWidget(module),
        WidgetType.PieChart => new MiniPieWidget(module),
        WidgetType.Tachometer => new MiniTachometerWidget(module),
        WidgetType.Speed => new SpeedWidget(module),
        WidgetType.NetworkChart => new MiniNetworkChartWidget(module),
        WidgetType.Memory => new MemoryDualWidget(module),
        WidgetType.Battery => new BatteryBarWidget(module, detailsOnly: false),
        WidgetType.BatteryDetails => new BatteryBarWidget(module, detailsOnly: true),
        WidgetType.Stack => new StackBarWidget(module),
        WidgetType.Dot => new DotBarWidget(module),
        WidgetType.Label => new LabelBarWidget(module),
        WidgetType.Text => new TextTemplateBarWidget(module),
        WidgetType.Icon => new IconBarWidget(module),
        _ => new MiniWidget(module)
    };
}
