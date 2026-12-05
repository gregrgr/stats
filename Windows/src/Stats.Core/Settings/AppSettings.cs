using Stats.Core.Models;

namespace Stats.Core.Settings;

public sealed class WidgetConfig
{
    public string ColorKey { get; set; } = SColorPalette.SystemAccent;
    public string SecondaryColorKey { get; set; } = "secondRed";
    public bool ShowLabel { get; set; } = true;
    public bool ShowBox { get; set; } = false;
    public bool ShowFrame { get; set; } = false;
    public bool ShowValueOverlay { get; set; } = false;
    public bool GradientFill { get; set; } = true;
    public bool Monochrome { get; set; } = false;
    public int HistoryPoints { get; set; } = 60;
    public ScaleMode Scale { get; set; } = ScaleMode.None;
    public SpeedPictogramMode Pictogram { get; set; } = SpeedPictogramMode.Arrows;
    public SpeedPictogramColorMode PictogramColor { get; set; } = SpeedPictogramColorMode.Default;
    public bool TwoRows { get; set; } = true;
    public bool ShowUnits { get; set; } = true;
    public bool ReverseOrder { get; set; } = false;
    public BatteryAdditionalMode BatteryAdditional { get; set; } = BatteryAdditionalMode.Percentage;
    public bool BatteryColorize { get; set; } = true;
    public bool BatteryXl { get; set; } = false;
    public StackLayoutMode StackLayout { get; set; } = StackLayoutMode.Auto;
    public string TextTemplate { get; set; } = "";
    public bool AnimateIcon { get; set; } = true;
}

public sealed class WorldClockConfig
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = "Local";
    public string TimeZoneId { get; set; } = TimeZoneInfo.Local.Id;
    public string Format { get; set; } = "HH:mm:ss";
    public bool ShowInBar { get; set; } = true;
    public bool ShowInPopup { get; set; } = true;
}

public sealed class ModuleSettings
{
    public bool Enabled { get; set; }
    public int Position { get; set; }
    public int UpdateIntervalSeconds { get; set; } = 1;
    public List<WidgetType> ActiveWidgets { get; set; } = [];
    public Dictionary<WidgetType, WidgetConfig> WidgetConfigs { get; set; } = [];

    public int TopProcessesCount { get; set; } = 8;
    public int ChartHistoryPoints { get; set; } = 180;
    public ScaleMode ChartScale { get; set; } = ScaleMode.None;
    public double ChartFixedScale { get; set; } = 1.0;

    public string ChartColor { get; set; } = SColorPalette.SystemAccent;
    public string PrimaryColor { get; set; } = "secondBlue";
    public string SecondaryColor { get; set; } = "secondRed";
    public string TertiaryColor { get; set; } = "secondOrange";
    public string FourthColor { get; set; } = "pink";
    public string IdleColor { get; set; } = "lightGray";

    // CPU / RAM / GPU options
    public bool ShowPerCoreBar { get; set; } = false;
    public bool SplitBarValue { get; set; } = true;
    public string SelectedDeviceId { get; set; } = "auto";

    // Disk & Network options
    public bool ShowRemovableDisks { get; set; } = true;
    public bool ExpandSmartDetails { get; set; } = false;
    public DataSizeBase SpeedBase { get; set; } = DataSizeBase.Byte;
    public SpeedUnitMode SpeedUnit { get; set; } = SpeedUnitMode.Auto;
    public bool ReverseOrder { get; set; } = false;
    public bool ShowPublicIp { get; set; } = true;
    public bool ShowCountryFlag { get; set; } = true;
    public int PublicIpRefreshHours { get; set; } = 12;
    public string ConnectivityHost { get; set; } = "1.1.1.1";
    public int ConnectivityIntervalSeconds { get; set; } = 2;
    public bool VpnMode { get; set; } = false;

    // Sensors options
    public FanDisplayMode FanDisplayMode { get; set; } = FanDisplayMode.Rpm;
    public List<string> PinnedSensorKeys { get; set; } = [];
    public List<string> HiddenSensorKeys { get; set; } = [];
    public string MiniSensorKey { get; set; } = "";

    // Battery options
    public bool LongTimeFormat { get; set; } = false;

    // Bluetooth options
    public List<string> PinnedBluetoothIds { get; set; } = [];

    // Clock options
    public bool ShowCalendar { get; set; } = true;
    public bool ShowWeekNumbers { get; set; } = false;
    public List<WorldClockConfig> Clocks { get; set; } = [];

    // Notifications
    public bool NotificationEnabled { get; set; } = false;
    public double NotificationThreshold { get; set; } = 0.80;
    public double NotificationLowThreshold { get; set; } = 0.20;
    public bool NotifyOnConnectionChange { get; set; } = false;
    public int NotificationConsecutive { get; set; } = 2;

    public WidgetConfig GetOrCreateWidgetConfig(WidgetType widget)
    {
        if (!WidgetConfigs.TryGetValue(widget, out var cfg))
        {
            cfg = CreateDefaultWidgetConfig(widget);
            WidgetConfigs[widget] = cfg;
        }
        return cfg;
    }

    private static WidgetConfig CreateDefaultWidgetConfig(WidgetType widget) => widget switch
    {
        WidgetType.Mini => new WidgetConfig { ColorKey = SColorPalette.Monochrome, ShowLabel = true },
        WidgetType.LineChart => new WidgetConfig { ColorKey = SColorPalette.SystemAccent, GradientFill = true, HistoryPoints = 60, ShowLabel = false },
        WidgetType.BarChart => new WidgetConfig { ColorKey = SColorPalette.Utilization, ShowBox = true, ShowLabel = false },
        WidgetType.Speed => new WidgetConfig { ColorKey = "secondBlue", SecondaryColorKey = "secondRed", Pictogram = SpeedPictogramMode.Arrows, TwoRows = true },
        WidgetType.NetworkChart => new WidgetConfig { ColorKey = "secondBlue", SecondaryColorKey = "secondRed", GradientFill = true, HistoryPoints = 60 },
        WidgetType.Battery => new WidgetConfig { BatteryAdditional = BatteryAdditionalMode.Percentage, BatteryColorize = true },
        _ => new WidgetConfig()
    };
}

public sealed class AppSettings
{
    public int SchemaVersion { get; set; } = 1;
    public bool FirstRunCompleted { get; set; } = false;
    public string Language { get; set; } = "auto";
    public AppThemeMode Theme { get; set; } = AppThemeMode.System;
    public TemperatureUnitMode TemperatureUnit { get; set; } = TemperatureUnitMode.Celsius;
    public bool StartAtLogin { get; set; } = false;
    public bool Paused { get; set; } = false;

    // Windows Status Bar & Tray
    public bool ShowStatusBar { get; set; } = true;
    public StatusBarPosition StatusBarPosition { get; set; } = StatusBarPosition.TopRight;
    public double StatusBarX { get; set; } = 200;
    public double StatusBarY { get; set; } = 8;
    public bool StatusBarTopmost { get; set; } = true;
    public double StatusBarOpacity { get; set; } = 0.94;
    public bool StatusBarHideOnFullscreen { get; set; } = true;
    public bool ShowTrayIcon { get; set; } = true;
    public string TrayIconMode { get; set; } = "app"; // app, cpu, ram

    // Combined Modules (macOS Stats OneView)
    public bool CombinedModules { get; set; } = false;
    public CombinedDisplayMode CombinedDisplay { get; set; } = CombinedDisplayMode.Widgets;
    public int CombinedSpacing { get; set; } = 4;
    public bool CombinedSeparator { get; set; } = false;
    public bool CombinedPopup { get; set; } = true;
    public bool CombinedAlternateDetails { get; set; } = true;

    public Dictionary<ModuleType, ModuleSettings> Modules { get; set; } = [];

    public static AppSettings CreateDefault()
    {
        var settings = new AppSettings();
        var index = 0;
        foreach (var desc in ModuleCatalog.All)
        {
            var mod = new ModuleSettings
            {
                Enabled = desc.DefaultEnabled,
                Position = index++,
                UpdateIntervalSeconds = desc.DefaultIntervalSeconds,
                ActiveWidgets = [desc.DefaultWidget],
                TopProcessesCount = desc.Type == ModuleType.Disk ? 5 : 8,
            };

            switch (desc.Type)
            {
                case ModuleType.Cpu:
                    mod.PrimaryColor = "secondBlue";   // User
                    mod.SecondaryColor = "secondRed";  // System
                    mod.IdleColor = "lightGray";
                    break;
                case ModuleType.Ram:
                    mod.PrimaryColor = "secondBlue";   // App
                    mod.TertiaryColor = "secondOrange";// Kernel/Wired
                    mod.FourthColor = "pink";          // Cached/Compressed
                    mod.IdleColor = "lightGray";
                    break;
                case ModuleType.Disk:
                    mod.PrimaryColor = "secondBlue";   // Read / Main
                    mod.SecondaryColor = "secondRed";  // Write
                    mod.ChartFixedScale = 500 * 1024 * 1024;
                    break;
                case ModuleType.Network:
                    mod.PrimaryColor = "secondBlue";   // Download
                    mod.SecondaryColor = "secondRed";  // Upload
                    mod.ChartFixedScale = 12 * 1024 * 1024;
                    break;
                case ModuleType.Clock:
                    mod.Clocks =
                    [
                        new WorldClockConfig { Id = "local", Name = "Local", TimeZoneId = TimeZoneInfo.Local.Id, Format = "HH:mm:ss", ShowInBar = true, ShowInPopup = true },
                        new WorldClockConfig { Id = "utc", Name = "UTC", TimeZoneId = TimeZoneInfo.Utc.Id, Format = "HH:mm", ShowInBar = false, ShowInPopup = true },
                        new WorldClockConfig { Id = "tokyo", Name = "Tokyo", TimeZoneId = "Tokyo Standard Time", Format = "HH:mm", ShowInBar = false, ShowInPopup = true },
                        new WorldClockConfig { Id = "newyork", Name = "New York", TimeZoneId = "Eastern Standard Time", Format = "HH:mm", ShowInBar = false, ShowInPopup = true },
                        new WorldClockConfig { Id = "london", Name = "London", TimeZoneId = "GMT Standard Time", Format = "HH:mm", ShowInBar = false, ShowInPopup = true }
                    ];
                    break;
            }

            mod.GetOrCreateWidgetConfig(desc.DefaultWidget);
            settings.Modules[desc.Type] = mod;
        }

        return settings;
    }

    public ModuleSettings GetModule(ModuleType type)
    {
        if (!Modules.TryGetValue(type, out var mod))
        {
            var defaults = CreateDefault();
            mod = defaults.Modules[type];
            Modules[type] = mod;
        }
        return mod;
    }

    public void EnsureAllModules()
    {
        var defaults = CreateDefault();
        foreach (var kv in defaults.Modules)
        {
            if (!Modules.ContainsKey(kv.Key))
                Modules[kv.Key] = kv.Value;
            else if (Modules[kv.Key].ActiveWidgets.Count == 0)
                Modules[kv.Key].ActiveWidgets.Add(ModuleCatalog.Get(kv.Key).DefaultWidget);
        }
        if (Modules[ModuleType.Clock].Clocks.Count == 0)
        {
            Modules[ModuleType.Clock].Clocks = defaults.Modules[ModuleType.Clock].Clocks;
        }
    }

    public void ApplyPreset(string presetName)
    {
        foreach (var desc in ModuleCatalog.All)
        {
            var m = GetModule(desc.Type);
            m.Enabled = false;
            m.ActiveWidgets.Clear();
        }

        void Enable(ModuleType type, params WidgetType[] widgets)
        {
            var m = GetModule(type);
            m.Enabled = true;
            m.ActiveWidgets = [.. widgets];
            foreach (var w in widgets) m.GetOrCreateWidgetConfig(w);
        }

        switch (presetName)
        {
            case "Basic":
                Enable(ModuleType.Cpu, WidgetType.Mini);
                Enable(ModuleType.Ram, WidgetType.Mini);
                break;
            case "Recommended":
                Enable(ModuleType.Cpu, WidgetType.Mini);
                Enable(ModuleType.Ram, WidgetType.BarChart);
                Enable(ModuleType.Disk, WidgetType.BarChart);
                Enable(ModuleType.Network, WidgetType.Speed);
                break;
            case "Extended":
                Enable(ModuleType.Cpu, WidgetType.LineChart);
                Enable(ModuleType.Gpu, WidgetType.Mini);
                Enable(ModuleType.Ram, WidgetType.BarChart);
                Enable(ModuleType.Disk, WidgetType.BarChart);
                Enable(ModuleType.Sensors, WidgetType.Stack);
                Enable(ModuleType.Network, WidgetType.Speed);
                Enable(ModuleType.Battery, WidgetType.Battery);
                break;
            case "All":
                Enable(ModuleType.Cpu, WidgetType.Mini, WidgetType.LineChart);
                Enable(ModuleType.Gpu, WidgetType.Mini);
                Enable(ModuleType.Ram, WidgetType.Mini);
                Enable(ModuleType.Disk, WidgetType.Mini);
                Enable(ModuleType.Sensors, WidgetType.Stack);
                Enable(ModuleType.Network, WidgetType.Speed);
                Enable(ModuleType.Battery, WidgetType.Battery);
                Enable(ModuleType.Bluetooth, WidgetType.Stack);
                Enable(ModuleType.Clock, WidgetType.Stack);
                break;
            default: // Default
                Enable(ModuleType.Cpu, WidgetType.Mini);
                Enable(ModuleType.Ram, WidgetType.Mini);
                Enable(ModuleType.Disk, WidgetType.Mini);
                Enable(ModuleType.Network, WidgetType.Speed);
                Enable(ModuleType.Battery, WidgetType.Battery);
                break;
        }

        foreach (var desc in ModuleCatalog.All)
        {
            var m = GetModule(desc.Type);
            if (m.ActiveWidgets.Count == 0)
                m.ActiveWidgets.Add(desc.DefaultWidget);
        }
    }
}
