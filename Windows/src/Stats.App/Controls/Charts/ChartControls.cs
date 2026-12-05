using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Stats.App.Resources;
using Stats.App.Services;
using Stats.Core.Models;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using FontFamily = System.Windows.Media.FontFamily;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;
using Size = System.Windows.Size;

namespace Stats.App.Controls.Charts;

public sealed class LineChartControl : FrameworkElement
{
    private DoublePoint?[] _points = [];
    private Point? _hoverPoint;

    public Color StrokeColor { get; set; } = Color.FromRgb(10, 132, 255);
    public bool GradientFill { get; set; } = true;
    public bool ShowTooltip { get; set; } = true;
    public ScaleMode Scale { get; set; } = ScaleMode.None;
    public double FixedScale { get; set; } = 1.0;
    public Func<double, string>? ValueFormatter { get; set; }

    public LineChartControl()
    {
        SnapsToDevicePixels = false;
        MouseMove += (_, e) => { if (ShowTooltip) { _hoverPoint = e.GetPosition(this); InvalidateVisual(); } };
        MouseLeave += (_, _) => { if (_hoverPoint.HasValue) { _hoverPoint = null; InvalidateVisual(); } };
    }

    public void Update(LineChartData data)
    {
        _points = data.Snapshot();
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var w = ActualWidth;
        var h = ActualHeight;
        if (w <= 2 || h <= 2) return;

        var pal = ThemeManager.Current;
        dc.DrawRoundedRectangle(pal.CardBgBrush, new Pen(pal.BorderBrush, 0.8), new Rect(0, 0, w, h), 8, 8);

        // Subtle horizontal reference gridlines (25%, 50%, 75%)
        var gridPen = new Pen(new SolidColorBrush(Color.FromArgb(pal.IsDark ? (byte)16 : (byte)14, pal.PrimaryText.R, pal.PrimaryText.G, pal.PrimaryText.B)), 0.7)
        {
            DashStyle = new DashStyle([2, 3], 0)
        };
        gridPen.Freeze();
        dc.DrawLine(gridPen, new Point(6, h * 0.25), new Point(w - 6, h * 0.25));
        dc.DrawLine(gridPen, new Point(6, h * 0.50), new Point(w - 6, h * 0.50));
        dc.DrawLine(gridPen, new Point(6, h * 0.75), new Point(w - 6, h * 0.75));

        if (_points.Length < 2) return;

        double maxVal = 1.0;
        if (Scale != ScaleMode.None)
        {
            double observed = 0;
            foreach (var p in _points)
                if (p.HasValue && p.Value.Value > observed) observed = p.Value.Value;
            maxVal = observed > 0 ? observed : 1.0;
        }

        const double pad = 4;
        var plotW = w - pad * 2;
        var plotH = h - pad * 2;
        var stepX = plotW / (_points.Length - 1);

        var coords = new List<Point>(_points.Length);
        for (var i = 0; i < _points.Length; i++)
        {
            var p = _points[i];
            if (!p.HasValue) continue;
            var scaledY = ScaleMath.ScaleValue(Scale, p.Value.Value, maxVal, 0.01, plotH, FixedScale);
            coords.Add(new Point(pad + i * stepX, h - pad - scaledY));
        }

        if (coords.Count >= 2)
        {
            var (lineGeom, fillGeom) = BuildSmoothCurve(coords, h - pad);

            if (GradientFill)
            {
                var grad = new LinearGradientBrush(
                    Color.FromArgb(105, StrokeColor.R, StrokeColor.G, StrokeColor.B),
                    Color.FromArgb(4, StrokeColor.R, StrokeColor.G, StrokeColor.B),
                    new Point(0, 0), new Point(0, 1));
                grad.Freeze();
                dc.DrawGeometry(grad, null, fillGeom);
            }

            var pen = new Pen(new SolidColorBrush(StrokeColor), 1.8)
            {
                LineJoin = PenLineJoin.Round,
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };
            pen.Freeze();
            dc.DrawGeometry(null, pen, lineGeom);
        }

        if (ShowTooltip && _hoverPoint.HasValue)
        {
            var idx = Math.Clamp((int)Math.Round((_hoverPoint.Value.X - pad) / stepX), 0, _points.Length - 1);
            var sample = _points[idx];
            if (sample.HasValue)
            {
                var x = pad + idx * stepX;
                var scaledY = ScaleMath.ScaleValue(Scale, sample.Value.Value, maxVal, 0.01, plotH, FixedScale);
                var y = h - pad - scaledY;

                var guidePen = new Pen(pal.BorderBrush, 1) { DashStyle = DashStyles.Dash };
                dc.DrawLine(guidePen, new Point(x, pad), new Point(x, h - pad));
                dc.DrawEllipse(new SolidColorBrush(StrokeColor), new Pen(Brushes.White, 1.5), new Point(x, y), 3.6, 3.6);

                var label = ValueFormatter is not null
                    ? ValueFormatter(sample.Value.Value)
                    : $"{sample.Value.Value * 100:0.0}%";
                var text = $"{label} · {sample.Value.Timestamp:HH:mm:ss}";
                DrawFloatingBadge(dc, text, x, pad + 2, w);
            }
        }
    }

    internal static (StreamGeometry Line, StreamGeometry Fill) BuildSmoothCurve(List<Point> pts, double baseY)
    {
        var line = new StreamGeometry();
        var fill = new StreamGeometry();
        using (var lg = line.Open())
        using (var fg = fill.Open())
        {
            lg.BeginFigure(pts[0], false, false);
            fg.BeginFigure(new Point(pts[0].X, baseY), true, true);
            fg.LineTo(pts[0], false, false);

            for (var i = 1; i < pts.Count; i++)
            {
                var prev = pts[i - 1];
                var curr = pts[i];
                var mid = new Point((prev.X + curr.X) * 0.5, (prev.Y + curr.Y) * 0.5);
                if (i == 1)
                {
                    lg.LineTo(mid, true, true);
                    fg.LineTo(mid, true, true);
                }
                else
                {
                    lg.QuadraticBezierTo(prev, mid, true, true);
                    fg.QuadraticBezierTo(prev, mid, true, true);
                }
            }

            var last = pts[^1];
            lg.LineTo(last, true, true);
            fg.LineTo(last, true, true);
            fg.LineTo(new Point(last.X, baseY), false, false);
        }
        line.Freeze();
        fill.Freeze();
        return (line, fill);
    }

    internal static void DrawFloatingBadge(DrawingContext dc, string text, double anchorX, double y, double totalW)
    {
        var pal = ThemeManager.Current;
        var ft = new FormattedText(
            text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface(VectorIcons.UiFont, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
            11.5, pal.PrimaryTextBrush, 1.0);
        var bw = ft.Width + 14;
        var bh = ft.Height + 6;
        var bx = Math.Clamp(anchorX - bw / 2, 4, Math.Max(4, totalW - bw - 4));
        dc.DrawRoundedRectangle(pal.WindowBgBrush, new Pen(pal.BorderBrush, 0.9), new Rect(bx, y, bw, bh), 6, 6);
        dc.DrawText(ft, new Point(bx + 7, y + 3));
    }
}

public sealed class ColumnChartControl : FrameworkElement
{
    private double[] _values = [];
    private int? _hoverIndex;

    public Color BarColor { get; set; } = Color.FromRgb(10, 132, 255);

    public ColumnChartControl()
    {
        MouseMove += (_, e) =>
        {
            if (_values.Length == 0 || ActualWidth <= 0) return;
            _hoverIndex = Math.Clamp((int)(e.GetPosition(this).X / ActualWidth * _values.Length), 0, _values.Length - 1);
            InvalidateVisual();
        };
        MouseLeave += (_, _) => { _hoverIndex = null; InvalidateVisual(); };
    }

    public void Update(double[] values)
    {
        _values = values;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var w = ActualWidth;
        var h = ActualHeight;
        if (w <= 2 || h <= 2) return;

        var pal = ThemeManager.Current;
        dc.DrawRoundedRectangle(pal.CardBgBrush, new Pen(pal.BorderBrush, 0.8), new Rect(0, 0, w, h), 8, 8);
        if (_values.Length == 0) return;

        const double pad = 5;
        var availW = w - pad * 2;
        var availH = h - pad * 2;
        var gap = _values.Length > 16 ? 2.0 : 3.0;
        var barW = Math.Max(2.5, (availW - gap * (_values.Length - 1)) / _values.Length);
        var radius = Math.Min(barW / 2, 2.5);

        var barBrush = new SolidColorBrush(BarColor);
        barBrush.Freeze();

        for (var i = 0; i < _values.Length; i++)
        {
            var x = pad + i * (barW + gap);
            dc.DrawRoundedRectangle(pal.TrackBgBrush, null, new Rect(x, pad, barW, availH), radius, radius);
            var v = Math.Clamp(_values[i], 0, 1);
            var bh = Math.Max(v > 0.01 ? 3 : 0, availH * v);
            if (bh > 0)
            {
                var brush = _hoverIndex == i ? pal.AccentBrush : barBrush;
                dc.DrawRoundedRectangle(brush, null, new Rect(x, h - pad - bh, barW, bh), radius, radius);
            }
        }

        if (_hoverIndex.HasValue && _hoverIndex.Value < _values.Length)
        {
            var i = _hoverIndex.Value;
            LineChartControl.DrawFloatingBadge(dc, $"Core {i + 1}: {_values[i] * 100:0}%", pad + i * (barW + gap), 3, w);
        }
    }
}

public sealed class PieChartControl : FrameworkElement
{
    private (double Ratio, Color Color)[] _segments = [];
    private string _centerText = "0%";
    private string? _subText;

    public double LineWidth { get; set; } = 10.5;
    public Color TrackColor { get; set; } = Color.FromArgb(42, 148, 152, 164);

    public void Update(double totalRatio, (double Ratio, Color Color)[] segments, string? centerText = null, string? subText = null)
    {
        _segments = segments;
        _centerText = centerText ?? $"{Math.Round(Math.Clamp(totalRatio, 0, 1) * 100):0}%";
        _subText = subText;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var w = ActualWidth;
        var h = ActualHeight;
        var diameter = Math.Min(w, h) - LineWidth - 4;
        if (diameter <= 8) return;

        var center = new Point(w / 2, h / 2);
        var radius = diameter / 2;

        var trackPen = new Pen(new SolidColorBrush(TrackColor), LineWidth);
        trackPen.Freeze();
        dc.DrawEllipse(null, trackPen, center, radius, radius);

        double startAngle = -90;
        foreach (var (ratio, color) in _segments)
        {
            var clamped = Math.Clamp(ratio, 0, 1);
            if (clamped <= 0.002) continue;
            var sweep = clamped * 359.8;
            DrawArc(dc, center, radius, startAngle, sweep, color, LineWidth);
            startAngle += sweep;
        }

        var pal = ThemeManager.Current;
        var fontSize = Math.Max(12, Math.Min(21, diameter * 0.25));
        var ft = new FormattedText(
            _centerText, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface(VectorIcons.DisplayFont, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
            fontSize, pal.PrimaryTextBrush, 1.0);
        var ty = _subText is null ? center.Y - ft.Height / 2 : center.Y - ft.Height / 2 - 6;
        dc.DrawText(ft, new Point(center.X - ft.Width / 2, ty));

        if (!string.IsNullOrEmpty(_subText))
        {
            var sub = new FormattedText(
                _subText, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface(VectorIcons.UiFont, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
                10.5, pal.SecondaryTextBrush, 1.0);
            dc.DrawText(sub, new Point(center.X - sub.Width / 2, ty + ft.Height - 1));
        }
    }

    internal static void DrawArc(DrawingContext dc, Point center, double radius, double startDeg, double sweepDeg, Color color, double thickness)
    {
        if (sweepDeg <= 0.1) return;
        double sRad = startDeg * Math.PI / 180.0;
        double eRad = (startDeg + sweepDeg) * Math.PI / 180.0;

        var startPt = new Point(center.X + radius * Math.Cos(sRad), center.Y + radius * Math.Sin(sRad));
        var endPt = new Point(center.X + radius * Math.Cos(eRad), center.Y + radius * Math.Sin(eRad));

        var geom = new StreamGeometry();
        using (var ctx = geom.Open())
        {
            ctx.BeginFigure(startPt, false, false);
            ctx.ArcTo(endPt, new Size(radius, radius), 0, sweepDeg > 180, SweepDirection.Clockwise, true, false);
        }
        geom.Freeze();

        var pen = new Pen(new SolidColorBrush(color), thickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        pen.Freeze();
        dc.DrawGeometry(null, pen, geom);
    }
}

public sealed class BarChartControl : FrameworkElement
{
    private (double Ratio, Color Color)[] _segments = [];

    public void Update(params (double Ratio, Color Color)[] segments)
    {
        _segments = segments;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var w = ActualWidth;
        var h = ActualHeight;
        if (w <= 2 || h <= 2) return;

        var pal = ThemeManager.Current;
        var r = Math.Min(h / 2, 5);
        dc.DrawRoundedRectangle(pal.TrackBgBrush, null, new Rect(0, 0, w, h), r, r);

        double x = 0;
        dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h), r, r));
        foreach (var (ratio, color) in _segments)
        {
            var sw = Math.Clamp(ratio, 0, 1) * w;
            if (sw <= 0.5) continue;
            var b = new SolidColorBrush(color);
            b.Freeze();
            dc.DrawRectangle(b, null, new Rect(x, 0, sw, h));
            x += sw;
            if (x >= w) break;
        }
        dc.Pop();
    }
}

public sealed class NetworkChartControl : FrameworkElement
{
    private DualPoint?[] _points = [];
    private Point? _hover;

    public Color UploadColor { get; set; } = Color.FromRgb(255, 69, 58);
    public Color DownloadColor { get; set; } = Color.FromRgb(10, 132, 255);
    public bool ReverseOrder { get; set; } = false;
    public ScaleMode Scale { get; set; } = ScaleMode.Linear;
    public double FixedScale { get; set; } = 12 * 1024 * 1024;
    public Func<double, string>? SpeedFormatter { get; set; }

    public NetworkChartControl()
    {
        MouseMove += (_, e) => { _hover = e.GetPosition(this); InvalidateVisual(); };
        MouseLeave += (_, _) => { _hover = null; InvalidateVisual(); };
    }

    public void Update(NetworkChartData data)
    {
        _points = data.Snapshot();
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var w = ActualWidth;
        var h = ActualHeight;
        if (w <= 2 || h <= 2) return;

        var pal = ThemeManager.Current;
        dc.DrawRoundedRectangle(pal.CardBgBrush, new Pen(pal.BorderBrush, 0.8), new Rect(0, 0, w, h), 8, 8);

        var midY = h / 2;
        dc.DrawLine(new Pen(pal.BorderBrush, 0.8), new Point(4, midY), new Point(w - 4, midY));
        if (_points.Length < 2) return;

        double maxUp = 1024, maxDown = 1024;
        foreach (var p in _points)
        {
            if (!p.HasValue) continue;
            if (p.Value.Upload > maxUp) maxUp = p.Value.Upload;
            if (p.Value.Download > maxDown) maxDown = p.Value.Download;
        }
        var maxBoth = Math.Max(maxUp, maxDown);

        const double pad = 4;
        var plotW = w - pad * 2;
        var halfH = midY - pad - 1;
        var stepX = plotW / (_points.Length - 1);

        var topColor = ReverseOrder ? DownloadColor : UploadColor;
        var botColor = ReverseOrder ? UploadColor : DownloadColor;

        DrawHalf(dc, true, topColor, pad, midY, halfH, stepX, maxBoth, p => ReverseOrder ? p.Download : p.Upload);
        DrawHalf(dc, false, botColor, pad, midY, halfH, stepX, maxBoth, p => ReverseOrder ? p.Upload : p.Download);

        if (_hover.HasValue)
        {
            var idx = Math.Clamp((int)Math.Round((_hover.Value.X - pad) / stepX), 0, _points.Length - 1);
            var s = _points[idx];
            if (s.HasValue)
            {
                var fmt = SpeedFormatter ?? (v => $"{v:0}");
                var txt = $"↑ {fmt(s.Value.Upload)}   ↓ {fmt(s.Value.Download)}";
                LineChartControl.DrawFloatingBadge(dc, txt, pad + idx * stepX, 4, w);
            }
        }
    }

    private void DrawHalf(DrawingContext dc, bool upward, Color color, double pad, double midY, double halfH, double stepX, double maxVal, Func<DualPoint, double> selector)
    {
        var coords = new List<Point>(_points.Length);
        var scale = Scale == ScaleMode.None ? ScaleMode.Linear : Scale;
        for (var i = 0; i < _points.Length; i++)
        {
            var p = _points[i];
            if (!p.HasValue) continue;
            var val = selector(p.Value);
            var dy = ScaleMath.ScaleValue(scale, val, maxVal, 100, halfH, FixedScale);
            coords.Add(new Point(pad + i * stepX, upward ? midY - dy : midY + dy));
        }

        if (coords.Count < 2) return;
        var (line, fill) = LineChartControl.BuildSmoothCurve(coords, midY);

        var grad = new LinearGradientBrush(
            Color.FromArgb(85, color.R, color.G, color.B),
            Color.FromArgb(8, color.R, color.G, color.B),
            new Point(0, upward ? 0 : 1),
            new Point(0, upward ? 1 : 0));
        grad.Freeze();
        dc.DrawGeometry(grad, null, fill);

        var pen = new Pen(new SolidColorBrush(color), 1.5)
        {
            LineJoin = PenLineJoin.Round,
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        pen.Freeze();
        dc.DrawGeometry(null, pen, line);
    }
}

public sealed class GridChartControl : FrameworkElement
{
    private bool?[] _values = [];
    public int Columns { get; set; } = 30;
    public int Rows { get; set; } = 3;

    public void Update(GridChartData data)
    {
        _values = data.Snapshot();
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var w = ActualWidth;
        var h = ActualHeight;
        if (w <= 2 || h <= 2) return;

        var pal = ThemeManager.Current;
        dc.DrawRoundedRectangle(pal.CardBgBrush, new Pen(pal.BorderBrush, 0.8), new Rect(0, 0, w, h), 8, 8);

        const double pad = 5;
        const double gap = 2.2;
        var cellW = (w - pad * 2 - gap * (Columns - 1)) / Columns;
        var cellH = (h - pad * 2 - gap * (Rows - 1)) / Rows;
        if (cellW <= 1 || cellH <= 1) return;

        var okBrush = new SolidColorBrush(Color.FromRgb(48, 209, 88)); okBrush.Freeze();
        var failBrush = new SolidColorBrush(Color.FromRgb(255, 69, 58)); failBrush.Freeze();

        int idx = 0;
        for (var r = 0; r < Rows; r++)
        {
            for (var c = 0; c < Columns; c++)
            {
                var x = pad + c * (cellW + gap);
                var y = pad + r * (cellH + gap);
                Brush b = pal.TrackBgBrush;
                if (idx < _values.Length && _values[idx].HasValue)
                    b = _values[idx]!.Value ? okBrush : failBrush;
                dc.DrawRoundedRectangle(b, null, new Rect(x, y, cellW, cellH), 2, 2);
                idx++;
            }
        }
    }
}

public sealed class BatteryVisualControl : FrameworkElement
{
    public double Level { get; set; } = 0.85;
    public bool IsCharging { get; set; }
    public bool Colorize { get; set; } = true;

    public void Update(double level, bool isCharging, bool colorize = true)
    {
        Level = Math.Clamp(level, 0, 1);
        IsCharging = isCharging;
        Colorize = colorize;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var w = ActualWidth;
        var h = ActualHeight;
        if (w <= 12 || h <= 8) return;

        var pal = ThemeManager.Current;
        var capW = Math.Max(3, w * 0.075);
        var bodyW = w - capW - 3;
        var bodyRect = new Rect(1.5, 1.5, bodyW, h - 3);
        var radius = Math.Min(7, h * 0.24);

        dc.DrawRoundedRectangle(pal.CardBgBrush, new Pen(pal.PrimaryTextBrush, 1.8), bodyRect, radius, radius);
        var capH = h * 0.38;
        dc.DrawRoundedRectangle(pal.PrimaryTextBrush, null, new Rect(bodyW + 3, (h - capH) / 2, capW, capH), 1.8, 1.8);

        var fillColor = !Colorize ? pal.PrimaryText
            : IsCharging ? Color.FromRgb(48, 209, 88)
            : Level <= 0.15 ? Color.FromRgb(255, 69, 58)
            : Level <= 0.30 ? Color.FromRgb(255, 159, 10)
            : Color.FromRgb(48, 209, 88);

        var innerW = Math.Max(0, (bodyW - 6) * Level);
        if (innerW > 1)
        {
            var grad = new LinearGradientBrush(
                Color.FromArgb(245, fillColor.R, fillColor.G, fillColor.B),
                Color.FromArgb(200, fillColor.R, fillColor.G, fillColor.B),
                new Point(0, 0), new Point(0, 1));
            grad.Freeze();
            dc.DrawRoundedRectangle(grad, null, new Rect(4.5, 4.5, innerW, Math.Max(2, h - 9)), Math.Max(2, radius - 2.5), Math.Max(2, radius - 2.5));
        }

        if (IsCharging && h >= 18)
        {
            var cx = 1.5 + bodyW / 2;
            var cy = h / 2;
            var bolt = new StreamGeometry();
            using (var ctx = bolt.Open())
            {
                ctx.BeginFigure(new Point(cx + 2, cy - h * 0.28), true, true);
                ctx.LineTo(new Point(cx - 4, cy + 1), true, false);
                ctx.LineTo(new Point(cx, cy + 1), true, false);
                ctx.LineTo(new Point(cx - 2, cy + h * 0.28), true, false);
                ctx.LineTo(new Point(cx + 4, cy - 1), true, false);
                ctx.LineTo(new Point(cx, cy - 1), true, false);
            }
            bolt.Freeze();
            dc.DrawGeometry(Brushes.White, new Pen(new SolidColorBrush(Color.FromArgb(120, 0, 0, 0)), 0.7), bolt);
        }
    }
}

public sealed class BatteryChartControl : FrameworkElement
{
    private BatteryPoint[] _points = [];

    public void Update(BatteryChartData data)
    {
        _points = data.Snapshot();
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var w = ActualWidth;
        var h = ActualHeight;
        if (w <= 2 || h <= 2) return;

        var pal = ThemeManager.Current;
        dc.DrawRoundedRectangle(pal.CardBgBrush, new Pen(pal.BorderBrush, 0.8), new Rect(0, 0, w, h), 8, 8);
        if (_points.Length == 0) return;

        const double pad = 5;
        var plotW = w - pad * 2;
        var plotH = h - pad * 2;
        var count = Math.Min(_points.Length, 60);
        var start = _points.Length - count;
        var barW = Math.Max(2.5, plotW / 60.0 - 1.2);

        var greenBg = new SolidColorBrush(Color.FromArgb(35, 48, 209, 88)); greenBg.Freeze();
        var greenBar = new SolidColorBrush(Color.FromRgb(48, 209, 88)); greenBar.Freeze();
        var blueBar = new SolidColorBrush(Color.FromRgb(10, 132, 255)); blueBar.Freeze();

        for (var i = 0; i < count; i++)
        {
            var pt = _points[start + i];
            var x = pad + (60 - count + i) * (plotW / 60.0);
            if (pt.IsCharging)
                dc.DrawRectangle(greenBg, null, new Rect(x, pad, barW + 1.2, plotH));
            var bh = Math.Max(2.5, plotH * pt.Level);
            dc.DrawRoundedRectangle(pt.IsCharging ? greenBar : blueBar, null, new Rect(x, h - pad - bh, barW, bh), 1.5, 1.5);
        }
    }
}

public sealed class AnalogClockFaceControl : FrameworkElement
{
    private DateTime _time = DateTime.Now;

    public AnalogClockFaceControl()
    {
        Width = 40;
        Height = 40;
    }

    public void Update(DateTime time)
    {
        _time = time;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var r = Math.Min(ActualWidth, ActualHeight) / 2 - 1.5;
        if (r <= 5) return;
        var c = new Point(ActualWidth / 2, ActualHeight / 2);
        var pal = ThemeManager.Current;

        dc.DrawEllipse(pal.CardBgBrush, new Pen(pal.BorderBrush, 1.25), c, r, r);

        var majorTickPen = new Pen(pal.SecondaryTextBrush, 1.3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        var minorTickPen = new Pen(pal.TertiaryTextBrush, 0.9) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        majorTickPen.Freeze();
        minorTickPen.Freeze();

        for (var i = 0; i < 12; i++)
        {
            var major = i % 3 == 0;
            var a = i * 30 * Math.PI / 180.0;
            var inner = r - (major ? 4.2 : 2.8);
            var p1 = new Point(c.X + inner * Math.Cos(a), c.Y + inner * Math.Sin(a));
            var p2 = new Point(c.X + (r - 1.3) * Math.Cos(a), c.Y + (r - 1.3) * Math.Sin(a));
            dc.DrawLine(major ? majorTickPen : minorTickPen, p1, p2);
        }

        var hAngle = ((_time.Hour % 12) + _time.Minute / 60.0) * 30 - 90;
        DrawHand(dc, c, r * 0.50, hAngle, pal.PrimaryTextBrush, 2.1);

        var mAngle = (_time.Minute + _time.Second / 60.0) * 6 - 90;
        DrawHand(dc, c, r * 0.72, mAngle, pal.PrimaryTextBrush, 1.5);

        var sAngle = _time.Second * 6 - 90;
        var red = new SolidColorBrush(Color.FromRgb(255, 69, 58)); red.Freeze();
        DrawHand(dc, c, r * 0.78, sAngle, red, 1.0);

        dc.DrawEllipse(red, null, c, 2.2, 2.2);
    }

    private static void DrawHand(DrawingContext dc, Point c, double len, double deg, Brush brush, double width)
    {
        var rad = deg * Math.PI / 180.0;
        var end = new Point(c.X + len * Math.Cos(rad), c.Y + len * Math.Sin(rad));
        var pen = new Pen(brush, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        pen.Freeze();
        dc.DrawLine(pen, c, end);
    }
}

public sealed class CalendarControl : Border
{
    private DateTime _displayMonth = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    private bool _showWeekNumbers;
    private readonly Grid _grid = new();
    private readonly TextBlock _headerTitle = new();

    public event Action<DateTime>? DateClicked;

    public CalendarControl(bool showWeekNumbers = false)
    {
        _showWeekNumbers = showWeekNumbers;
        CornerRadius = new CornerRadius(8);
        Padding = new Thickness(10, 8, 10, 10);
        BuildVisual();
        RenderMonth();
    }

    public void SetShowWeekNumbers(bool show)
    {
        if (_showWeekNumbers == show) return;
        _showWeekNumbers = show;
        RenderMonth();
    }

    private void BuildVisual()
    {
        var pal = ThemeManager.Current;
        Background = pal.CardBgBrush;
        BorderBrush = pal.BorderBrush;
        BorderThickness = new Thickness(0.8);

        var root = new StackPanel();
        var nav = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };

        var prevBtn = MakeNavButton(IconKind.ChevronLeft, () => { _displayMonth = _displayMonth.AddMonths(-1); RenderMonth(); });
        var nextBtn = MakeNavButton(IconKind.ChevronRight, () => { _displayMonth = _displayMonth.AddMonths(1); RenderMonth(); });
        DockPanel.SetDock(prevBtn, Dock.Left);
        DockPanel.SetDock(nextBtn, Dock.Right);

        _headerTitle.HorizontalAlignment = HorizontalAlignment.Center;
        _headerTitle.VerticalAlignment = VerticalAlignment.Center;
        _headerTitle.FontFamily = VectorIcons.UiFont;
        _headerTitle.FontSize = 14;
        _headerTitle.FontWeight = FontWeights.SemiBold;
        _headerTitle.Foreground = pal.PrimaryTextBrush;
        _headerTitle.Cursor = Cursors.Hand;
        _headerTitle.MouseLeftButtonUp += (_, _) =>
        {
            _displayMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            RenderMonth();
        };

        nav.Children.Add(prevBtn);
        nav.Children.Add(nextBtn);
        nav.Children.Add(_headerTitle);

        root.Children.Add(nav);
        root.Children.Add(_grid);
        Child = root;
    }

    private static Button MakeNavButton(IconKind icon, Action onClick)
    {
        var pal = ThemeManager.Current;
        var btn = new Button
        {
            Content = VectorIcons.Create(icon, 14, pal.SecondaryTextBrush, 1.9),
            Width = 26,
            Height = 26,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        btn.Click += (_, _) => onClick();
        return btn;
    }

    public void RenderMonth()
    {
        var pal = ThemeManager.Current;
        Background = pal.CardBgBrush;
        BorderBrush = pal.BorderBrush;
        _headerTitle.Foreground = pal.PrimaryTextBrush;
        _headerTitle.Text = _displayMonth.ToString("yyyy MMM", CultureInfo.CurrentCulture);

        _grid.Children.Clear();
        _grid.ColumnDefinitions.Clear();
        _grid.RowDefinitions.Clear();

        var cols = _showWeekNumbers ? 8 : 7;
        for (var c = 0; c < cols; c++)
            _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (var r = 0; r < 7; r++)
            _grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(27) });

        var offset = _showWeekNumbers ? 1 : 0;
        var dtf = CultureInfo.CurrentCulture.DateTimeFormat;
        var firstDow = (int)dtf.FirstDayOfWeek;

        if (_showWeekNumbers)
            AddCell(0, 0, "W", pal.TertiaryTextBrush, false);

        for (var i = 0; i < 7; i++)
        {
            var name = dtf.ShortestDayNames[(firstDow + i) % 7];
            AddCell(0, i + offset, name, pal.SecondaryTextBrush, true);
        }

        var firstOfMonth = _displayMonth;
        var startDelta = ((int)firstOfMonth.DayOfWeek - firstDow + 7) % 7;
        var cursor = firstOfMonth.AddDays(-startDelta);
        var today = DateTime.Today;

        for (var r = 1; r <= 6; r++)
        {
            if (_showWeekNumbers)
            {
                var wk = ISOWeek.GetWeekOfYear(cursor.AddDays(3));
                AddCell(r, 0, wk.ToString(), pal.TertiaryTextBrush, false);
            }

            for (var c = 0; c < 7; c++)
            {
                var dayDate = cursor;
                var isCurrentMonth = dayDate.Month == _displayMonth.Month;
                var isToday = dayDate == today;
                var fg = isToday ? Brushes.White : isCurrentMonth ? pal.PrimaryTextBrush : pal.TertiaryTextBrush;

                var cell = new Border
                {
                    Width = 25,
                    Height = 25,
                    CornerRadius = new CornerRadius(12.5),
                    Background = isToday ? new SolidColorBrush(Color.FromRgb(255, 69, 58)) : Brushes.Transparent,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Cursor = Cursors.Hand,
                    ToolTip = dayDate.ToLongDateString()
                };
                cell.Child = new TextBlock
                {
                    Text = dayDate.Day.ToString(),
                    FontFamily = VectorIcons.UiFont,
                    FontSize = 12.5,
                    FontWeight = isToday ? FontWeights.SemiBold : FontWeights.Normal,
                    Foreground = fg,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                cell.MouseLeftButtonUp += (_, _) => DateClicked?.Invoke(dayDate);

                Grid.SetRow(cell, r);
                Grid.SetColumn(cell, c + offset);
                _grid.Children.Add(cell);
                cursor = cursor.AddDays(1);
            }
        }
    }

    private void AddCell(int row, int col, string text, Brush fg, bool bold)
    {
        var tb = new TextBlock
        {
            Text = text,
            FontFamily = VectorIcons.UiFont,
            FontSize = 11,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            Foreground = fg,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetRow(tb, row);
        Grid.SetColumn(tb, col);
        _grid.Children.Add(tb);
    }
}
