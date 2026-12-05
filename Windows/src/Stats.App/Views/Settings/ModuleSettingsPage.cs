using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Stats.App.Resources;
using Stats.App.Services;
using Stats.Core.Localization;
using Stats.Core.Models;
using Stats.Core.Settings;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;

namespace Stats.App.Views.Settings;

public sealed class ModuleSettingsPage : StackPanel
{
    private readonly ModuleType _module;
    private readonly TelemetryHub _hub;
    private readonly SettingsStore _store;
    private int _selectedTab; // 0: Module, 1: Widgets, 2: Popup, 3: Notifications

    public ModuleSettingsPage(ModuleType module, TelemetryHub hub, SettingsStore store)
    {
        _module = module;
        _hub = hub;
        _store = store;
        Margin = new Thickness(20, 12, 20, 22);
        Build();
    }

    public void Build()
    {
        Children.Clear();
        var desc = ModuleCatalog.Get(_module);
        var mod = _store.Current.GetModule(_module);
        var pal = ThemeManager.Current;

        Children.Add(BuildWidgetSelectorStrip(desc, mod));

        var tabBar = new Border
        {
            Background = pal.CardBgBrush,
            BorderBrush = pal.BorderBrush,
            BorderThickness = new Thickness(0.9),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(4),
            Margin = new Thickness(0, 2, 0, 14)
        };
        var tabGrid = new Grid();
        var tabs = new List<(int Id, string Label)>
        {
            (0, Localizer.T("Module")),
            (1, Localizer.T("Widgets"))
        };
        if (desc.HasPopup) tabs.Add((2, Localizer.T("Popup")));
        if (desc.HasNotifications) tabs.Add((3, Localizer.T("Notifications")));
        if (!tabs.Any(t => t.Id == _selectedTab)) _selectedTab = 0;

        for (var i = 0; i < tabs.Count; i++)
        {
            tabGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var tab = tabs[i];
            var active = _selectedTab == tab.Id;
            var btn = new Border
            {
                Background = active ? pal.AccentBrush : Brushes.Transparent,
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(8, 7, 8, 7),
                Cursor = Cursors.Hand
            };
            btn.Child = new TextBlock
            {
                Text = tab.Label,
                FontFamily = VectorIcons.UiFont,
                FontSize = 13.5,
                FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = active ? Brushes.White : pal.PrimaryTextBrush,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            btn.MouseLeftButtonUp += (_, _) => { _selectedTab = tab.Id; Build(); };
            Grid.SetColumn(btn, i);
            tabGrid.Children.Add(btn);
        }
        tabBar.Child = tabGrid;
        Children.Add(tabBar);

        switch (_selectedTab)
        {
            case 0: BuildModuleTab(desc, mod); break;
            case 1: BuildWidgetsTab(mod); break;
            case 2: BuildPopupTab(mod); break;
            case 3: BuildNotificationsTab(mod); break;
        }
    }

    private UIElement BuildWidgetSelectorStrip(ModuleDescriptor desc, ModuleSettings mod)
    {
        var pal = ThemeManager.Current;
        var wrap = new WrapPanel { Margin = new Thickness(0, 6, 0, 4) };

        foreach (var wt in desc.SupportedWidgets)
        {
            var isActive = mod.ActiveWidgets.Contains(wt);
            var chip = new Border
            {
                Background = isActive ? pal.AccentBrush : pal.HoverBgBrush,
                BorderBrush = isActive ? pal.AccentBrush : pal.BorderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 7, 12, 7),
                Margin = new Thickness(0, 0, 8, 8),
                Cursor = Cursors.Hand
            };
            var lblKey = wt switch
            {
                WidgetType.Memory => "MemoryWidget",
                WidgetType.Battery => "BatteryWidget",
                _ => wt.ToString()
            };
            var chipContent = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (isActive)
            {
                var chk = VectorIcons.Create(IconKind.Check, 13.5, Brushes.White, 2.3);
                if (chk is FrameworkElement fe) { fe.Margin = new Thickness(0, 0, 5, 0); fe.VerticalAlignment = VerticalAlignment.Center; }
                chipContent.Children.Add(chk);
            }
            chipContent.Children.Add(new TextBlock
            {
                Text = Localizer.T(lblKey),
                FontFamily = VectorIcons.UiFont,
                FontSize = 13.5,
                FontWeight = isActive ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = isActive ? Brushes.White : pal.PrimaryTextBrush,
                VerticalAlignment = VerticalAlignment.Center
            });
            chip.Child = chipContent;
            chip.MouseLeftButtonUp += (_, _) =>
            {
                if (isActive)
                {
                    if (mod.ActiveWidgets.Count > 1)
                        mod.ActiveWidgets.Remove(wt);
                }
                else
                {
                    mod.ActiveWidgets.Add(wt);
                    mod.GetOrCreateWidgetConfig(wt);
                    if (!mod.Enabled) mod.Enabled = true;
                }
                _store.Save();
                Build();
            };
            wrap.Children.Add(chip);
        }

        return SettingsUi.CreateSection(Localizer.T("Active widgets"), wrap);
    }

    private void BuildModuleTab(ModuleDescriptor desc, ModuleSettings mod)
    {
        var rows = new List<UIElement>();

        if (_module != ModuleType.Clock)
        {
            int[] intervals = [1, 2, 3, 5, 10, 15, 30, 60];
            rows.Add(SettingsUi.CreateRow(Localizer.T("Update interval"), SettingsUi.CreateCombo(
                intervals.Select(x => (x, $"{x} s")),
                mod.UpdateIntervalSeconds,
                v => { mod.UpdateIntervalSeconds = v; _store.Save(); }
            )));
        }

        if (_module is ModuleType.Cpu or ModuleType.Gpu or ModuleType.Ram or ModuleType.Disk or ModuleType.Network)
        {
            int[] counts = [0, 3, 5, 8, 10, 15];
            rows.Add(SettingsUi.CreateRow(Localizer.T("Number of top processes"), SettingsUi.CreateCombo(
                counts.Select(x => (x, x == 0 ? Localizer.T("Disabled") : x.ToString())),
                mod.TopProcessesCount,
                v => { mod.TopProcessesCount = v; _store.Save(); }
            )));
        }

        switch (_module)
        {
            case ModuleType.Cpu:
                rows.Add(SettingsUi.CreateRow(Localizer.T("Show per-core bars"), SettingsUi.CreateToggle(
                    mod.ShowPerCoreBar,
                    v => { mod.ShowPerCoreBar = v; _store.Save(); }
                )));
                break;

            case ModuleType.Gpu:
                var gpuItems = new List<(string, string)> { ("auto", Localizer.T("Automatic")) };
                gpuItems.AddRange(_hub.Gpu.Gpus.Select(g => (g.Id, g.Name)));
                rows.Add(SettingsUi.CreateRow("GPU", SettingsUi.CreateCombo(
                    gpuItems, mod.SelectedDeviceId, v => { mod.SelectedDeviceId = v; _store.Save(); }, 220)));
                break;

            case ModuleType.Disk:
                var driveItems = new List<(string, string)> { ("auto", Localizer.T("Automatic")) };
                driveItems.AddRange(_hub.Disk.Drives.Select(d => (d.Id, d.Name)));
                rows.Add(SettingsUi.CreateRow(Localizer.T("Disk"), SettingsUi.CreateCombo(
                    driveItems, mod.SelectedDeviceId, v => { mod.SelectedDeviceId = v; _store.Save(); }, 200)));
                rows.Add(SettingsUi.CreateRow(Localizer.T("Show removable disks"), SettingsUi.CreateToggle(
                    mod.ShowRemovableDisks, v => { mod.ShowRemovableDisks = v; _store.Save(); })));
                AddSpeedOptions(rows, mod);
                break;

            case ModuleType.Network:
                var nicItems = new List<(string, string)> { ("auto", Localizer.T("Automatic")) };
                nicItems.AddRange(_hub.Network.Adapters.Select(a => (a.Id, $"{a.Name} ({a.TypeName})")));
                rows.Add(SettingsUi.CreateRow(Localizer.T("Interface"), SettingsUi.CreateCombo(
                    nicItems, mod.SelectedDeviceId, v => { mod.SelectedDeviceId = v; _store.Save(); }, 210)));
                AddSpeedOptions(rows, mod);
                rows.Add(SettingsUi.CreateRow(Localizer.T("Show public IP"), SettingsUi.CreateToggle(
                    mod.ShowPublicIp, v => { mod.ShowPublicIp = v; _store.Save(); })));
                rows.Add(SettingsUi.CreateRow(Localizer.T("Show country flag"), SettingsUi.CreateToggle(
                    mod.ShowCountryFlag, v => { mod.ShowCountryFlag = v; _store.Save(); })));

                var hostBox = new TextBox { Text = mod.ConnectivityHost, Width = 140, Height = 25, VerticalContentAlignment = VerticalAlignment.Center };
                hostBox.LostFocus += (_, _) => { mod.ConnectivityHost = hostBox.Text.Trim(); _store.Save(); };
                rows.Add(SettingsUi.CreateRow(Localizer.T("Connectivity check host"), hostBox));
                rows.Add(SettingsUi.CreateRow("VPN Mode", SettingsUi.CreateToggle(
                    mod.VpnMode, v => { mod.VpnMode = v; _store.Save(); })));
                break;

            case ModuleType.Sensors:
                rows.Add(SettingsUi.CreateRow(Localizer.T("Fan display"), SettingsUi.CreateCombo(
                    [(FanDisplayMode.Rpm, "RPM"), (FanDisplayMode.Percentage, "%")],
                    mod.FanDisplayMode, v => { mod.FanDisplayMode = v; _store.Save(); })));
                break;

            case ModuleType.Battery:
                rows.Add(SettingsUi.CreateRow(Localizer.T("Time remaining"), SettingsUi.CreateCombo(
                    [(false, "Short (1:30)"), (true, "Long (1h 30m)")],
                    mod.LongTimeFormat, v => { mod.LongTimeFormat = v; _store.Save(); })));
                break;
        }

        if (rows.Count > 0)
            Children.Add(SettingsUi.CreateSection(Localizer.T("Module"), rows.ToArray()));

        // Extra module-specific panels
        if (_module == ModuleType.Sensors)
            BuildSensorsPicker(mod);
        else if (_module == ModuleType.Clock)
            BuildWorldClocksManager(mod);
    }

    private void AddSpeedOptions(List<UIElement> rows, ModuleSettings mod)
    {
        rows.Add(SettingsUi.CreateRow(Localizer.T("Speed base"), SettingsUi.CreateCombo(
            [(DataSizeBase.Byte, "Byte (B/s)"), (DataSizeBase.Bit, "Bit (b/s)")],
            mod.SpeedBase, v => { mod.SpeedBase = v; _store.Save(); })));
        rows.Add(SettingsUi.CreateRow(Localizer.T("Speed unit"), SettingsUi.CreateCombo(
            [
                (SpeedUnitMode.Auto, Localizer.T("Automatic")),
                (SpeedUnitMode.KB, "KB/Kb"),
                (SpeedUnitMode.MB, "MB/Mb"),
                (SpeedUnitMode.GB, "GB/Gb")
            ],
            mod.SpeedUnit, v => { mod.SpeedUnit = v; _store.Save(); })));
    }

    private void BuildSensorsPicker(ModuleSettings mod)
    {
        var allSensors = _hub.Sensors.Sensors.Concat(_hub.Sensors.Fans).Take(25).ToList();
        if (allSensors.Count == 0) return;
        var rows = new List<UIElement>();
        foreach (var s in allSensors)
        {
            var key = s.Key;
            var pinned = mod.PinnedSensorKeys.Contains(key);
            rows.Add(SettingsUi.CreateRow($"{s.Name} ({s.Value:0.#} {s.Unit})", SettingsUi.CreateToggle(
                pinned,
                on =>
                {
                    if (on && !mod.PinnedSensorKeys.Contains(key)) mod.PinnedSensorKeys.Add(key);
                    else if (!on) mod.PinnedSensorKeys.Remove(key);
                    _store.Save();
                })));
        }
        Children.Add(SettingsUi.CreateSection("Status bar sensors (Stack widget)", rows.ToArray()));
    }

    private void BuildWorldClocksManager(ModuleSettings mod)
    {
        var rows = new List<UIElement>();
        foreach (var c in mod.Clocks.ToList())
        {
            var clock = c;
            var controls = new StackPanel { Orientation = Orientation.Horizontal };
            var barChk = new CheckBox { Content = "Bar", IsChecked = clock.ShowInBar, Margin = new Thickness(0, 0, 8, 0), Foreground = ThemeManager.Current.SecondaryTextBrush, VerticalAlignment = VerticalAlignment.Center };
            barChk.Checked += (_, _) => { clock.ShowInBar = true; _store.Save(); };
            barChk.Unchecked += (_, _) => { clock.ShowInBar = false; _store.Save(); };

            var popChk = new CheckBox { Content = "Popup", IsChecked = clock.ShowInPopup, Margin = new Thickness(0, 0, 8, 0), Foreground = ThemeManager.Current.SecondaryTextBrush, VerticalAlignment = VerticalAlignment.Center };
            popChk.Checked += (_, _) => { clock.ShowInPopup = true; _store.Save(); };
            popChk.Unchecked += (_, _) => { clock.ShowInPopup = false; _store.Save(); };

            var delBtn = SettingsUi.CreateActionButton("✕", () =>
            {
                if (mod.Clocks.Count > 1)
                {
                    mod.Clocks.Remove(clock);
                    _store.Save();
                    Build();
                }
            });

            controls.Children.Add(barChk);
            controls.Children.Add(popChk);
            controls.Children.Add(delBtn);
            rows.Add(SettingsUi.CreateRow($"{clock.Name} ({clock.Format})", controls, clock.TimeZoneId));
        }

        // Quick-add timezone row
        var tzCombo = new ComboBox { Width = 180, Height = 26 };
        var zones = TimeZoneInfo.GetSystemTimeZones();
        foreach (var tz in zones) tzCombo.Items.Add(new ComboBoxItem { Content = tz.DisplayName, Tag = tz });
        tzCombo.SelectedIndex = 0;

        var addBtn = SettingsUi.CreateActionButton($"+ {Localizer.T("Add")}", () =>
        {
            if (tzCombo.SelectedItem is ComboBoxItem { Tag: TimeZoneInfo tz })
            {
                var shortName = tz.StandardName.Replace(" Standard Time", "");
                mod.Clocks.Add(new WorldClockConfig
                {
                    Name = shortName.Length > 18 ? shortName[..18] : shortName,
                    TimeZoneId = tz.Id,
                    Format = "HH:mm",
                    ShowInBar = false,
                    ShowInPopup = true
                });
                _store.Save();
                Build();
            }
        }, accent: true);

        var addPanel = new StackPanel { Orientation = Orientation.Horizontal };
        addPanel.Children.Add(tzCombo);
        addBtn.Margin = new Thickness(6, 0, 0, 0);
        addPanel.Children.Add(addBtn);
        rows.Add(SettingsUi.CreateRow(Localizer.T("Add"), addPanel));

        Children.Add(SettingsUi.CreateSection(Localizer.T("Clocks"), rows.ToArray()));
    }

    private void BuildWidgetsTab(ModuleSettings mod)
    {
        var colorItems = SColorPalette.NamedColors.Select(c => (c.Key, c.Label)).ToList();

        foreach (var wt in mod.ActiveWidgets)
        {
            var cfg = mod.GetOrCreateWidgetConfig(wt);
            var rows = new List<UIElement>();

            if (wt is WidgetType.Mini or WidgetType.LineChart or WidgetType.BarChart or WidgetType.Memory)
            {
                rows.Add(SettingsUi.CreateRow(Localizer.T("Color"), SettingsUi.CreateCombo(
                    colorItems, cfg.ColorKey, v => { cfg.ColorKey = v; _store.Save(); })));
            }

            if (wt == WidgetType.Mini)
            {
                rows.Add(SettingsUi.CreateRow(Localizer.T("Show label"), SettingsUi.CreateToggle(
                    cfg.ShowLabel, v => { cfg.ShowLabel = v; _store.Save(); })));
            }
            else if (wt == WidgetType.LineChart)
            {
                rows.Add(SettingsUi.CreateRow(Localizer.T("Gradient fill"), SettingsUi.CreateToggle(
                    cfg.GradientFill, v => { cfg.GradientFill = v; _store.Save(); })));
                rows.Add(SettingsUi.CreateRow(Localizer.T("Show frame"), SettingsUi.CreateToggle(
                    cfg.ShowFrame, v => { cfg.ShowFrame = v; _store.Save(); })));
                rows.Add(SettingsUi.CreateRow(Localizer.T("Show box"), SettingsUi.CreateToggle(
                    cfg.ShowBox, v => { cfg.ShowBox = v; _store.Save(); })));
                rows.Add(SettingsUi.CreateRow("Overlay %", SettingsUi.CreateToggle(
                    cfg.ShowValueOverlay, v => { cfg.ShowValueOverlay = v; _store.Save(); })));
                rows.Add(SettingsUi.CreateRow(Localizer.T("Chart history"), SettingsUi.CreateCombo(
                    [(30, "30 pts"), (60, "60 pts"), (90, "90 pts"), (120, "120 pts")],
                    cfg.HistoryPoints, v => { cfg.HistoryPoints = v; _store.Save(); })));
            }
            else if (wt == WidgetType.BarChart)
            {
                rows.Add(SettingsUi.CreateRow(Localizer.T("Show box"), SettingsUi.CreateToggle(
                    cfg.ShowBox, v => { cfg.ShowBox = v; _store.Save(); })));
                rows.Add(SettingsUi.CreateRow(Localizer.T("Show frame"), SettingsUi.CreateToggle(
                    cfg.ShowFrame, v => { cfg.ShowFrame = v; _store.Save(); })));
            }
            else if (wt == WidgetType.Speed)
            {
                rows.Add(SettingsUi.CreateRow("Pictogram", SettingsUi.CreateCombo(
                    [
                        (SpeedPictogramMode.Arrows, "Arrows (▲▼)"),
                        (SpeedPictogramMode.Dots, "Dots (●)"),
                        (SpeedPictogramMode.Chars, "Chars (U/D)"),
                        (SpeedPictogramMode.None, Localizer.T("None"))
                    ],
                    cfg.Pictogram, v => { cfg.Pictogram = v; _store.Save(); })));
                rows.Add(SettingsUi.CreateRow("Two rows", SettingsUi.CreateToggle(
                    cfg.TwoRows, v => { cfg.TwoRows = v; _store.Save(); })));
                rows.Add(SettingsUi.CreateRow("Show units", SettingsUi.CreateToggle(
                    cfg.ShowUnits, v => { cfg.ShowUnits = v; _store.Save(); })));
            }
            else if (wt is WidgetType.Battery or WidgetType.BatteryDetails)
            {
                rows.Add(SettingsUi.CreateRow("Display", SettingsUi.CreateCombo(
                    [
                        (BatteryAdditionalMode.Percentage, "Percentage"),
                        (BatteryAdditionalMode.Time, "Time"),
                        (BatteryAdditionalMode.PercentageAndTime, "Percentage & Time"),
                        (BatteryAdditionalMode.None, "Icon only")
                    ],
                    cfg.BatteryAdditional, v => { cfg.BatteryAdditional = v; _store.Save(); })));
                rows.Add(SettingsUi.CreateRow("Colorize", SettingsUi.CreateToggle(
                    cfg.BatteryColorize, v => { cfg.BatteryColorize = v; _store.Save(); })));
            }
            else if (wt == WidgetType.Text)
            {
                var box = new TextBox { Text = cfg.TextTemplate, Width = 200, Height = 26, VerticalContentAlignment = VerticalAlignment.Center };
                box.LostFocus += (_, _) => { cfg.TextTemplate = box.Text; _store.Save(); };
                rows.Add(SettingsUi.CreateRow("Template", box, "Vars: $usage, $temp, $mem.used, $mem.total, $download, $upload"));
            }
            else if (wt is WidgetType.PieChart or WidgetType.Tachometer)
            {
                rows.Add(SettingsUi.CreateRow("Monochrome", SettingsUi.CreateToggle(
                    cfg.Monochrome, v => { cfg.Monochrome = v; _store.Save(); })));
            }
            else if (wt == WidgetType.Icon && _module == ModuleType.Sensors)
            {
                rows.Add(SettingsUi.CreateRow("Animate fan icon", SettingsUi.CreateToggle(
                    cfg.AnimateIcon, v => { cfg.AnimateIcon = v; _store.Save(); })));
            }

            if (rows.Count > 0)
                Children.Add(SettingsUi.CreateSection(Localizer.T(wt.ToString()), rows.ToArray()));
        }
    }

    private void BuildPopupTab(ModuleSettings mod)
    {
        var rows = new List<UIElement>();
        var colorItems = SColorPalette.NamedColors.Select(c => (c.Key, c.Label)).ToList();

        if (_module is ModuleType.Cpu or ModuleType.Gpu or ModuleType.Ram or ModuleType.Disk or ModuleType.Network)
        {
            rows.Add(SettingsUi.CreateRow(Localizer.T("Chart history"), SettingsUi.CreateCombo(
                [(60, "1 min"), (120, "2 min"), (180, "3 min"), (300, "5 min"), (600, "10 min")],
                mod.ChartHistoryPoints, v => { mod.ChartHistoryPoints = v; _store.Save(); })));

            rows.Add(SettingsUi.CreateRow(Localizer.T("Scaling"), SettingsUi.CreateCombo(
                [
                    (ScaleMode.None, Localizer.T("None")),
                    (ScaleMode.Linear, "Linear"),
                    (ScaleMode.Square, "Square"),
                    (ScaleMode.Cube, "Cube"),
                    (ScaleMode.Logarithmic, "Logarithmic")
                ],
                mod.ChartScale, v => { mod.ChartScale = v; _store.Save(); })));

            rows.Add(SettingsUi.CreateRow("Primary color", SettingsUi.CreateCombo(
                colorItems, mod.PrimaryColor, v => { mod.PrimaryColor = v; _store.Save(); })));
            rows.Add(SettingsUi.CreateRow("Secondary color", SettingsUi.CreateCombo(
                colorItems, mod.SecondaryColor, v => { mod.SecondaryColor = v; _store.Save(); })));
        }

        if (_module is ModuleType.Disk or ModuleType.Network)
        {
            rows.Add(SettingsUi.CreateRow(Localizer.T("Reverse order"), SettingsUi.CreateToggle(
                mod.ReverseOrder, v => { mod.ReverseOrder = v; _store.Save(); })));
        }

        if (_module == ModuleType.Clock)
        {
            rows.Add(SettingsUi.CreateRow(Localizer.T("Calendar"), SettingsUi.CreateToggle(
                mod.ShowCalendar, v => { mod.ShowCalendar = v; _store.Save(); })));
            rows.Add(SettingsUi.CreateRow(Localizer.T("Show week numbers"), SettingsUi.CreateToggle(
                mod.ShowWeekNumbers, v => { mod.ShowWeekNumbers = v; _store.Save(); })));
        }

        if (rows.Count > 0)
            Children.Add(SettingsUi.CreateSection(Localizer.T("Popup"), rows.ToArray()));
    }

    private void BuildNotificationsTab(ModuleSettings mod)
    {
        var rows = new List<UIElement>
        {
            SettingsUi.CreateRow(Localizer.T("Enable alert"), SettingsUi.CreateToggle(
                mod.NotificationEnabled, v => { mod.NotificationEnabled = v; _store.Save(); }))
        };

        if (_module == ModuleType.Network)
        {
            rows.Add(SettingsUi.CreateRow("Notify on connection status change", SettingsUi.CreateToggle(
                mod.NotifyOnConnectionChange, v => { mod.NotifyOnConnectionChange = v; _store.Save(); })));
        }
        else if (_module is ModuleType.Battery or ModuleType.Bluetooth)
        {
            double[] levels = [0.05, 0.10, 0.15, 0.20, 0.25, 0.30, 0.40, 0.50];
            rows.Add(SettingsUi.CreateRow(Localizer.T("Low threshold"), SettingsUi.CreateCombo(
                levels.Select(x => (x, $"{x * 100:0}%")),
                mod.NotificationLowThreshold, v => { mod.NotificationLowThreshold = v; _store.Save(); })));
        }
        else
        {
            double[] levels = [0.50, 0.60, 0.70, 0.75, 0.80, 0.85, 0.90, 0.95];
            rows.Add(SettingsUi.CreateRow(Localizer.T("High threshold"), SettingsUi.CreateCombo(
                levels.Select(x => (x, $"{x * 100:0}%")),
                mod.NotificationThreshold, v => { mod.NotificationThreshold = v; _store.Save(); })));
        }

        Children.Add(SettingsUi.CreateSection(Localizer.T("Notifications"), rows.ToArray()));
    }
}
