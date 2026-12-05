namespace Stats.Core.Models;

public enum ModuleType
{
    Cpu,
    Gpu,
    Ram,
    Disk,
    Sensors,
    Network,
    Battery,
    Bluetooth,
    Clock,
    Combined
}

public enum WidgetType
{
    Mini,
    LineChart,
    BarChart,
    PieChart,
    Tachometer,
    Label,
    Dot,
    Text,
    Speed,
    NetworkChart,
    Memory,
    Battery,
    BatteryDetails,
    Stack,
    Icon
}

public enum CombinedDisplayMode
{
    Widgets,
    AppIcon,
    MiniBars,
    ConcentricRings,
    ArcDial
}

public enum StatusBarPosition
{
    TopRight,
    TopCenter,
    TopLeft,
    TaskbarOverlay,
    BottomRight,
    Floating
}

public enum AppThemeMode
{
    System,
    Dark,
    Light
}

public enum TemperatureUnitMode
{
    System,
    Celsius,
    Fahrenheit
}

public enum DataSizeBase
{
    Byte,
    Bit
}

public enum SpeedUnitMode
{
    Auto,
    KB,
    MB,
    GB,
    TB
}

public enum SpeedPictogramMode
{
    Arrows,
    Dots,
    Chars,
    None
}

public enum SpeedPictogramColorMode
{
    Default,
    TransparentWhenIdle,
    Constant,
    None
}

public enum BatteryAdditionalMode
{
    Percentage,
    InnerPercentage,
    Time,
    PercentageAndTime,
    TimeAndPercentage,
    None
}

public enum StackLayoutMode
{
    Auto,
    OneRow,
    TwoRows
}

public enum FanDisplayMode
{
    Rpm,
    Percentage
}

public enum RamPressureLevel
{
    Normal,
    Warning,
    Critical
}

public record ModuleDescriptor(
    ModuleType Type,
    string Key,
    string DefaultTitle,
    bool DefaultEnabled,
    WidgetType DefaultWidget,
    WidgetType[] SupportedWidgets,
    bool HasSummary,
    bool HasPopup,
    bool HasNotifications,
    bool HasPortal,
    int DefaultIntervalSeconds = 1
);

public static class ModuleCatalog
{
    public static readonly IReadOnlyList<ModuleDescriptor> All =
    [
        new(
            ModuleType.Cpu, "CPU", "CPU", true, WidgetType.Mini,
            [WidgetType.Mini, WidgetType.LineChart, WidgetType.BarChart, WidgetType.PieChart, WidgetType.Tachometer, WidgetType.Label, WidgetType.Text, WidgetType.Icon],
            HasSummary: true, HasPopup: true, HasNotifications: true, HasPortal: true, DefaultIntervalSeconds: 1
        ),
        new(
            ModuleType.Gpu, "GPU", "GPU", false, WidgetType.Mini,
            [WidgetType.Mini, WidgetType.LineChart, WidgetType.BarChart, WidgetType.Tachometer, WidgetType.Label, WidgetType.Text, WidgetType.Icon],
            HasSummary: true, HasPopup: true, HasNotifications: true, HasPortal: true, DefaultIntervalSeconds: 2
        ),
        new(
            ModuleType.Ram, "RAM", "RAM", true, WidgetType.Mini,
            [WidgetType.Mini, WidgetType.LineChart, WidgetType.BarChart, WidgetType.PieChart, WidgetType.Memory, WidgetType.Tachometer, WidgetType.Dot, WidgetType.Label, WidgetType.Text, WidgetType.Icon],
            HasSummary: true, HasPopup: true, HasNotifications: true, HasPortal: true, DefaultIntervalSeconds: 1
        ),
        new(
            ModuleType.Disk, "Disk", "Disk", true, WidgetType.Mini,
            [WidgetType.Mini, WidgetType.BarChart, WidgetType.PieChart, WidgetType.Memory, WidgetType.Speed, WidgetType.NetworkChart, WidgetType.Dot, WidgetType.Label, WidgetType.Text, WidgetType.Icon],
            HasSummary: true, HasPopup: true, HasNotifications: true, HasPortal: true, DefaultIntervalSeconds: 2
        ),
        new(
            ModuleType.Sensors, "Sensors", "Sensors", false, WidgetType.Stack,
            [WidgetType.Stack, WidgetType.Mini, WidgetType.BarChart, WidgetType.Label, WidgetType.Icon],
            HasSummary: false, HasPopup: true, HasNotifications: true, HasPortal: true, DefaultIntervalSeconds: 2
        ),
        new(
            ModuleType.Network, "Network", "Network", true, WidgetType.Speed,
            [WidgetType.Speed, WidgetType.NetworkChart, WidgetType.Dot, WidgetType.Label, WidgetType.Text, WidgetType.Icon],
            HasSummary: false, HasPopup: true, HasNotifications: true, HasPortal: true, DefaultIntervalSeconds: 1
        ),
        new(
            ModuleType.Battery, "Battery", "Battery", true, WidgetType.Battery,
            [WidgetType.Battery, WidgetType.BatteryDetails, WidgetType.Mini, WidgetType.BarChart, WidgetType.Label, WidgetType.Text, WidgetType.Icon],
            HasSummary: true, HasPopup: true, HasNotifications: true, HasPortal: true, DefaultIntervalSeconds: 3
        ),
        new(
            ModuleType.Bluetooth, "Bluetooth", "Bluetooth", false, WidgetType.Stack,
            [WidgetType.Stack, WidgetType.Label, WidgetType.Icon],
            HasSummary: false, HasPopup: true, HasNotifications: true, HasPortal: false, DefaultIntervalSeconds: 10
        ),
        new(
            ModuleType.Clock, "Clock", "Clock", false, WidgetType.Stack,
            [WidgetType.Stack, WidgetType.Label, WidgetType.Icon],
            HasSummary: false, HasPopup: true, HasNotifications: false, HasPortal: true, DefaultIntervalSeconds: 1
        ),
    ];

    public static ModuleDescriptor Get(ModuleType type) =>
        All.First(m => m.Type == type);
}
