using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Stats.App.Services;
using Stats.Core.Models;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using FontFamily = System.Windows.Media.FontFamily;
using Path = System.Windows.Shapes.Path;

namespace Stats.App.Resources;

public enum IconKind
{
    Dashboard,
    Cpu,
    Gpu,
    Ram,
    Disk,
    Sensors,
    Network,
    Battery,
    Bluetooth,
    Clock,
    Settings,
    Activity,
    StatusBar,
    Pause,
    Play,
    Power,
    Close,
    Refresh,
    Reset,
    Calendar,
    Thermometer,
    Bolt,
    Timer,
    Globe,
    Pulse,
    ArrowUp,
    ArrowDown,
    ChevronDown,
    ChevronLeft,
    ChevronRight,
    Check,
    Drive,
    Pin
}

/// <summary>
/// Crisp 24x24 rounded-stroke geometric vector icons (SF Symbols / Fluent 2 aesthetic),
/// eliminating boxy/rigid Unicode glyphs across the entire Windows UI.
/// </summary>
public static class VectorIcons
{
    public static readonly FontFamily UiFont = new("Segoe UI Variable Text, Segoe UI, Microsoft YaHei UI");
    public static readonly FontFamily DisplayFont = new("Segoe UI Variable Display, Segoe UI, Microsoft YaHei UI");
    public static readonly FontFamily MonoFont = new("Segoe UI Variable Small, Segoe UI, Microsoft YaHei UI");

    public static IconKind ForModule(ModuleType module) => module switch
    {
        ModuleType.Cpu => IconKind.Cpu,
        ModuleType.Gpu => IconKind.Gpu,
        ModuleType.Ram => IconKind.Ram,
        ModuleType.Disk => IconKind.Disk,
        ModuleType.Sensors => IconKind.Sensors,
        ModuleType.Network => IconKind.Network,
        ModuleType.Battery => IconKind.Battery,
        ModuleType.Bluetooth => IconKind.Bluetooth,
        ModuleType.Clock => IconKind.Clock,
        _ => IconKind.Dashboard
    };

    public static UIElement Create(IconKind kind, double size = 16, Brush? stroke = null, double strokeThickness = 1.75)
    {
        var brush = stroke ?? ThemeManager.Current.PrimaryTextBrush;
        var geom = Geometry.Parse(GetPathData(kind));
        geom.Freeze();

        var path = new Path
        {
            Data = geom,
            Stroke = brush,
            StrokeThickness = strokeThickness,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            Fill = IsFilled(kind) ? brush : Brushes.Transparent,
            Stretch = Stretch.Uniform
        };

        return new Viewbox
        {
            Width = size,
            Height = size,
            Stretch = Stretch.Uniform,
            Child = new Canvas
            {
                Width = 24,
                Height = 24,
                Children = { path }
            }
        };
    }

    public static UIElement CreateDragGrip(Brush? dotBrush = null)
    {
        var b = dotBrush ?? ThemeManager.Current.TertiaryTextBrush;
        var canvas = new Canvas { Width = 8, Height = 16 };
        double[] xs = [1, 5];
        double[] ys = [2.5, 7, 11.5];
        foreach (var x in xs)
        {
            foreach (var y in ys)
            {
                var dot = new Ellipse { Width = 2.4, Height = 2.4, Fill = b };
                Canvas.SetLeft(dot, x);
                Canvas.SetTop(dot, y);
                canvas.Children.Add(dot);
            }
        }
        return canvas;
    }

    /// <summary>
    /// Smooth squircle brand emblem with soft gradient, inner bevel, and 3 rounded capsule bars.
    /// </summary>
    public static UIElement CreateBrandEmblem(double size = 68)
    {
        var radius = size * 0.24;
        var root = new Grid { Width = size, Height = size };

        var bg = new Border
        {
            CornerRadius = new CornerRadius(radius),
            Background = new LinearGradientBrush(
                Color.FromRgb(26, 138, 255),
                Color.FromRgb(88, 86, 238),
                new System.Windows.Point(0, 0),
                new System.Windows.Point(1, 1)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(65, 255, 255, 255)),
            BorderThickness = new Thickness(1)
        };
        bg.Effect = new System.Windows.Media.Effects.DropShadowEffect
        {
            BlurRadius = size * 0.24,
            ShadowDepth = size * 0.06,
            Opacity = 0.28,
            Color = Color.FromRgb(26, 100, 230)
        };
        root.Children.Add(bg);

        var barsCanvas = new Canvas { Width = 64, Height = 64 };
        void AddCapsule(double x, double h, byte alpha)
        {
            var r = new Rectangle
            {
                Width = 10,
                Height = h,
                RadiusX = 5,
                RadiusY = 5,
                Fill = new SolidColorBrush(Color.FromArgb(alpha, 255, 255, 255))
            };
            Canvas.SetLeft(r, x);
            Canvas.SetTop(r, 49 - h);
            barsCanvas.Children.Add(r);
        }
        AddCapsule(13, 19, 230);
        AddCapsule(27, 35, 255);
        AddCapsule(41, 26, 240);

        root.Children.Add(new Viewbox { Child = barsCanvas, Stretch = Stretch.Uniform });
        return root;
    }

    /// <summary>
    /// Crisp vector desktop/workstation emblem for the Hardware Dashboard hero.
    /// </summary>
    public static UIElement CreateDeviceEmblem(double size = 76)
    {
        var root = new Grid { Width = size, Height = size };
        var bg = new Border
        {
            CornerRadius = new CornerRadius(size * 0.24),
            Background = new LinearGradientBrush(
                Color.FromRgb(28, 136, 255),
                Color.FromRgb(74, 96, 240),
                new System.Windows.Point(0, 0),
                new System.Windows.Point(1, 1)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(65, 255, 255, 255)),
            BorderThickness = new Thickness(1)
        };
        bg.Effect = new System.Windows.Media.Effects.DropShadowEffect
        {
            BlurRadius = 16,
            ShadowDepth = 4,
            Opacity = 0.25,
            Color = Color.FromRgb(20, 90, 220)
        };
        root.Children.Add(bg);

        var monitor = new Path
        {
            Data = Geometry.Parse("M 4,5.5 A 2,2 0 0 1 6,3.5 H 18 A 2,2 0 0 1 20,5.5 V 14.5 A 2,2 0 0 1 18,16.5 H 6 A 2,2 0 0 1 4,14.5 Z M 12,16.5 V 20.5 M 8.5,20.5 H 15.5 M 7.5,11.5 L 10.2,9 L 12.8,11 L 16.5,7.5"),
            Stroke = Brushes.White,
            StrokeThickness = 1.7,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round
        };
        root.Children.Add(new Viewbox
        {
            Width = size * 0.56,
            Height = size * 0.56,
            Child = new Canvas { Width = 24, Height = 24, Children = { monitor } }
        });
        return root;
    }

    private static bool IsFilled(IconKind kind) => false;

    public static string GetPathData(IconKind kind) => kind switch
    {
        // 4 smooth rounded bento tiles
        IconKind.Dashboard =>
            "M 4.5,4.5 H 9.5 A 1,1 0 0 1 10.5,5.5 V 9.5 A 1,1 0 0 1 9.5,10.5 H 4.5 A 1,1 0 0 1 3.5,9.5 V 5.5 A 1,1 0 0 1 4.5,4.5 Z " +
            "M 14.5,4.5 H 19.5 A 1,1 0 0 1 20.5,5.5 V 9.5 A 1,1 0 0 1 19.5,10.5 H 14.5 A 1,1 0 0 1 13.5,9.5 V 5.5 A 1,1 0 0 1 14.5,4.5 Z " +
            "M 4.5,13.5 H 9.5 A 1,1 0 0 1 10.5,14.5 V 19.5 A 1,1 0 0 1 9.5,20.5 H 4.5 A 1,1 0 0 1 3.5,19.5 V 14.5 A 1,1 0 0 1 4.5,13.5 Z " +
            "M 14.5,13.5 H 19.5 A 1,1 0 0 1 20.5,14.5 V 19.5 A 1,1 0 0 1 19.5,20.5 H 14.5 A 1,1 0 0 1 13.5,19.5 V 14.5 A 1,1 0 0 1 14.5,13.5 Z",

        // Microchip with subtle pins & inner die
        IconKind.Cpu =>
            "M 7,5.5 H 17 A 1.5,1.5 0 0 1 18.5,7 V 17 A 1.5,1.5 0 0 1 17,18.5 H 7 A 1.5,1.5 0 0 1 5.5,17 V 7 A 1.5,1.5 0 0 1 7,5.5 Z " +
            "M 9.5,9.5 H 14.5 V 14.5 H 9.5 Z " +
            "M 9,2.5 V 5 M 12,2.5 V 5 M 15,2.5 V 5 M 9,19 V 21.5 M 12,19 V 21.5 M 15,19 V 21.5 " +
            "M 2.5,9 H 5 M 2.5,12 H 5 M 2.5,15 H 5 M 19,9 H 21.5 M 19,12 H 21.5 M 19,15 H 21.5",

        // Graphics card silhouette with fan ring
        IconKind.Gpu =>
            "M 3,6.5 H 19.5 A 1.5,1.5 0 0 1 21,8 V 15.5 A 1.5,1.5 0 0 1 19.5,17 H 3 Z " +
            "M 3,4.5 V 19.5 M 10.5,11.75 A 3,3 0 1 0 10.49,11.75 Z M 16.5,9.5 V 14 M 6.5,17 V 19.5 M 14.5,17 V 19.5",

        // Memory DIMM stick
        IconKind.Ram =>
            "M 3,7.5 H 21 A 1.5,1.5 0 0 1 22.5,9 V 15 A 1.5,1.5 0 0 1 21,16.5 H 3 A 1.5,1.5 0 0 1 1.5,15 V 9 A 1.5,1.5 0 0 1 3,7.5 Z " +
            "M 6,10.5 V 13.5 M 10,10.5 V 13.5 M 14,10.5 V 13.5 M 18,10.5 V 13.5 M 5,16.5 V 19 M 9,16.5 V 19 M 15,16.5 V 19 M 19,16.5 V 19",

        // Rounded SSD/HDD enclosure with status dot
        IconKind.Disk =>
            "M 4,5.5 H 20 A 2,2 0 0 1 22,7.5 V 16.5 A 2,2 0 0 1 20,18.5 H 4 A 2,2 0 0 1 2,16.5 V 7.5 A 2,2 0 0 1 4,5.5 Z " +
            "M 2.5,13.5 H 21.5 M 6,16 H 7 M 10,16 H 11",

        // Smooth thermometer sensor
        IconKind.Sensors =>
            "M 14,14.76 V 5 A 2,2 0 0 0 10,5 V 14.76 A 3.5,3.5 0 1 0 14,14.76 Z M 12,9 V 16",

        // Bidirectional network arrows
        IconKind.Network =>
            "M 7.5,4.5 V 18.5 M 4,8 L 7.5,4.5 L 11,8 M 16.5,19.5 V 5.5 M 13,16 L 16.5,19.5 L 20,16",

        // Battery outline + terminal + level bar
        IconKind.Battery =>
            "M 3.5,7 H 18.5 A 1.5,1.5 0 0 1 20,8.5 V 15.5 A 1.5,1.5 0 0 1 18.5,17 H 3.5 A 1.5,1.5 0 0 1 2,15.5 V 8.5 A 1.5,1.5 0 0 1 3.5,7 Z " +
            "M 22,10.5 V 13.5 M 6,10.5 V 13.5 M 9.5,10.5 V 13.5 M 13,10.5 V 13.5",

        // Clean Bluetooth rune
        IconKind.Bluetooth =>
            "M 7,7 L 17,17 L 12,21.5 V 2.5 L 17,7 L 7,17",

        // Clean round clock with hands
        IconKind.Clock =>
            "M 12,3 A 9,9 0 1 0 12.01,3 Z M 12,7.5 V 12 L 15.2,14",

        // Smooth gear / cog
        IconKind.Settings =>
            "M 12,9 A 3,3 0 1 0 12.01,9 Z " +
            "M 19.4,15 A 1.65,1.65 0 0 0 19.73,16.82 L 19.79,16.88 A 2,2 0 1 1 16.96,19.71 L 16.9,19.65 A 1.65,1.65 0 0 0 15.08,19.32 A 1.65,1.65 0 0 0 14.08,20.83 V 21 A 2,2 0 1 1 10.08,21 V 20.91 A 1.65,1.65 0 0 0 9,19.4 A 1.65,1.65 0 0 0 7.18,19.73 L 7.12,19.79 A 2,2 0 1 1 4.29,16.96 L 4.35,16.9 A 1.65,1.65 0 0 0 4.68,15.08 A 1.65,1.65 0 0 0 3.17,14.08 H 3 A 2,2 0 1 1 3,10.08 H 3.09 A 1.65,1.65 0 0 0 4.6,9 A 1.65,1.65 0 0 0 4.27,7.18 L 4.21,7.12 A 2,2 0 1 1 7.04,4.29 L 7.1,4.35 A 1.65,1.65 0 0 0 8.92,4.68 H 9 A 1.65,1.65 0 0 0 10,3.17 V 3 A 2,2 0 1 1 14,3 V 3.09 A 1.65,1.65 0 0 0 15,4.6 A 1.65,1.65 0 0 0 16.82,4.27 L 16.88,4.21 A 2,2 0 1 1 19.71,7.04 L 19.65,7.1 A 1.65,1.65 0 0 0 19.32,8.92 V 9 A 1.65,1.65 0 0 0 20.83,10 H 21 A 2,2 0 1 1 21,14 H 20.91 A 1.65,1.65 0 0 0 19.4,15 Z",

        // Activity pulse wave / monitor bars
        IconKind.Activity =>
            "M 3,12 H 7 L 10,5 L 14,19 L 17,12 H 21",

        // Dock / Status bar pill
        IconKind.StatusBar =>
            "M 4,7 H 20 A 2.5,2.5 0 0 1 22.5,9.5 V 14.5 A 2.5,2.5 0 0 1 20,17 H 4 A 2.5,2.5 0 0 1 1.5,14.5 V 9.5 A 2.5,2.5 0 0 1 4,7 Z M 6.5,12 H 9.5 M 12.5,12 H 17.5",

        IconKind.Pause => "M 8.5,5.5 V 18.5 M 15.5,5.5 V 18.5",
        IconKind.Play => "M 7,5.5 L 18.5,12 L 7,18.5 Z",
        IconKind.Power => "M 12,3 V 11.5 M 6.8,6.5 A 7.5,7.5 0 1 0 17.2,6.5",
        IconKind.Close => "M 6,6 L 18,18 M 18,6 L 6,18",
        IconKind.Refresh => "M 20,11 A 8,8 0 1 0 18.2,17.3 M 20,5 V 11 H 14",
        IconKind.Reset => "M 4,11 A 8,8 0 1 1 5.8,17.3 M 4,5 V 11 H 10",
        IconKind.Calendar =>
            "M 5,5 H 19 A 2,2 0 0 1 21,7 V 19 A 2,2 0 0 1 19,21 H 5 A 2,2 0 0 1 3,19 V 7 A 2,2 0 0 1 5,5 Z " +
            "M 3,10 H 21 M 8,3 V 6.5 M 16,3 V 6.5",

        IconKind.Thermometer => "M 14,14.76 V 5 A 2,2 0 0 0 10,5 V 14.76 A 3.5,3.5 0 1 0 14,14.76 Z",
        IconKind.Bolt => "M 13,2.5 L 5,13.5 H 12 L 11,21.5 L 19,10.5 H 12 Z",
        IconKind.Timer => "M 12,4 A 8,8 0 1 0 12.01,4 Z M 12,8 V 12 L 14.8,14",
        IconKind.Globe => "M 12,3 A 9,9 0 1 0 12.01,3 Z M 3.5,12 H 20.5 M 12,3 C 9,6.5 9,17.5 12,21 M 12,3 C 15,6.5 15,17.5 12,21",
        IconKind.Pulse => "M 3,12 H 7 L 10,6 L 14,18 L 17,12 H 21",
        IconKind.ArrowUp => "M 12,18 V 6 M 7,11 L 12,6 L 17,11",
        IconKind.ArrowDown => "M 12,6 V 18 M 7,13 L 12,18 L 17,13",
        IconKind.ChevronDown => "M 6,9 L 12,15 L 18,9",
        IconKind.ChevronLeft => "M 15,6 L 9,12 L 15,18",
        IconKind.ChevronRight => "M 9,6 L 15,12 L 9,18",
        IconKind.Check => "M 5,12.5 L 10,17.5 L 19,7",
        IconKind.Drive => "M 4,6 H 20 A 2,2 0 0 1 22,8 V 16 A 2,2 0 0 1 20,18 H 4 A 2,2 0 0 1 2,16 V 8 A 2,2 0 0 1 4,6 Z M 6.5,12 H 11",
        IconKind.Pin => "M 12,17 V 22 M 7,4 H 17 L 15.5,11 L 18,14 H 6 L 8.5,11 Z",
        _ => "M 12,4 A 8,8 0 1 0 12.01,4 Z"
    };
}
