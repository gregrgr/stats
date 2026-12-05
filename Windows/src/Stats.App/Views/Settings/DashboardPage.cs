using System.Windows;
using System.Windows.Controls;
using Stats.App.Resources;
using Stats.App.Services;
using Stats.Core.Helpers;
using Stats.Core.Localization;

namespace Stats.App.Views.Settings;

public sealed class DashboardPage : StackPanel
{
    private readonly TelemetryHub _hub;
    private TextBlock? _uptimeText;

    public DashboardPage(TelemetryHub hub)
    {
        _hub = hub;
        Margin = new Thickness(20, 14, 20, 22);
        Build();
    }

    public void Build()
    {
        Children.Clear();
        var pal = ThemeManager.Current;
        var info = _hub.SystemInfo.Read();

        var hero = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 18) };

        var emblem = VectorIcons.CreateDeviceEmblem(78);
        if (emblem is FrameworkElement fe)
        {
            fe.HorizontalAlignment = HorizontalAlignment.Center;
            fe.Margin = new Thickness(0, 0, 0, 12);
        }

        var title = new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(info.Model) || info.Model.Contains("System Product", StringComparison.OrdinalIgnoreCase)
                ? info.MachineName
                : $"{info.Manufacturer} {info.Model}".Trim(),
            FontFamily = VectorIcons.DisplayFont,
            FontSize = 20,
            FontWeight = FontWeights.SemiBold,
            Foreground = pal.PrimaryTextBrush,
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            MaxWidth = 520,
            HorizontalAlignment = HorizontalAlignment.Center
        };

        var osSub = new TextBlock
        {
            Text = $"{info.OsCaption} (Build {info.OsBuild})",
            FontFamily = VectorIcons.UiFont,
            FontSize = 13.5,
            Foreground = pal.SecondaryTextBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 4, 0, 0)
        };

        hero.Children.Add(emblem);
        hero.Children.Add(title);
        hero.Children.Add(osSub);
        Children.Add(hero);

        var cpuDesc = $"{info.CpuName}\n{info.PhysicalCores} Cores, {info.LogicalCores} Threads";

        var memDesc = info.MemoryDimms.Count > 0
            ? string.Join("\n", info.MemoryDimms.Select(d =>
                $"{d.Size} {d.Speed} {d.MemoryType} ({d.Slot})".Trim()))
            : Units.FormatBytes(_hub.Ram.TotalBytes);

        var gpuDesc = info.Gpus.Count > 0
            ? string.Join("\n", info.Gpus.Select(g =>
                g.VramBytes.HasValue ? $"{g.Name} ({Units.FormatBytes(g.VramBytes.Value)})" : g.Name))
            : "Unknown";

        var diskDesc = info.Disks.Count > 0
            ? string.Join("\n", info.Disks.Select(d => $"{d.Name} ({Units.FormatBytes(d.SizeBytes, false)})"))
            : "Unknown";

        var dispDesc = info.Displays.Count > 0
            ? string.Join("\n", info.Displays.Select(d => $"{d.Name}\n{d.Width}×{d.Height}, {d.RefreshRateHz} Hz"))
            : "Unknown";

        Children.Add(SettingsUi.CreateSection(null,
            SettingsUi.CreateInfoRow(Localizer.T("Processor"), cpuDesc),
            SettingsUi.CreateInfoRow(Localizer.T("Memory"), memDesc),
            SettingsUi.CreateInfoRow(Localizer.T("Graphics"), gpuDesc),
            SettingsUi.CreateInfoRow(Localizer.T("Disks"), diskDesc),
            SettingsUi.CreateInfoRow(Localizer.T("Display"), dispDesc)
        ));

        Children.Add(SettingsUi.CreateSection(null,
            SettingsUi.CreateInfoRow(Localizer.T("Motherboard"), info.Motherboard),
            SettingsUi.CreateInfoRow(Localizer.T("Serial number"), info.SerialNumber)
        ));

        _uptimeText = new TextBlock
        {
            Text = Units.FormatUptime(TimeSpan.FromMilliseconds(Environment.TickCount64)),
            FontFamily = VectorIcons.UiFont,
            FontSize = 13.5,
            Foreground = pal.SecondaryTextBrush
        };
        Children.Add(SettingsUi.CreateSection(null,
            SettingsUi.CreateRow(Localizer.T("Uptime"), _uptimeText)
        ));
    }

    public void RefreshUptime()
    {
        if (_uptimeText is not null)
            _uptimeText.Text = Units.FormatUptime(TimeSpan.FromMilliseconds(Environment.TickCount64));
    }
}
