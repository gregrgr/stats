using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using Stats.App.Resources;
using Stats.App.Services;
using Stats.Core.Helpers;
using Stats.Core.Localization;
using Stats.Core.Models;
using Stats.Core.Settings;
using Color = System.Windows.Media.Color;

namespace Stats.App.Views.Settings;

public sealed class AppSettingsPage : StackPanel
{
    private readonly TelemetryHub _hub;
    private readonly SettingsStore _store;
    private readonly Action _onAppearanceChanged;
    private readonly Action _onRestartUi;

    public AppSettingsPage(TelemetryHub hub, SettingsStore store, Action onAppearanceChanged, Action onRestartUi)
    {
        _hub = hub;
        _store = store;
        _onAppearanceChanged = onAppearanceChanged;
        _onRestartUi = onRestartUi;
        Margin = new Thickness(20, 14, 20, 22);
        Build();
    }

    public void Build()
    {
        Children.Clear();
        var s = _store.Current;
        var pal = ThemeManager.Current;

        // Smooth vector squircle brand hero
        var hero = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 18) };
        var badge = VectorIcons.CreateBrandEmblem(68);
        if (badge is FrameworkElement fe)
        {
            fe.HorizontalAlignment = HorizontalAlignment.Center;
            fe.Margin = new Thickness(0, 0, 0, 10);
        }
        hero.Children.Add(badge);
        hero.Children.Add(new TextBlock { Text = "Stats for Windows", FontFamily = VectorIcons.DisplayFont, FontSize = 19.5, FontWeight = FontWeights.SemiBold, Foreground = pal.PrimaryTextBrush, HorizontalAlignment = HorizontalAlignment.Center });
        hero.Children.Add(new TextBlock { Text = $"{Localizer.T("Version")} 1.0.0 · Inspired by exelban/stats", FontFamily = VectorIcons.UiFont, FontSize = 13, Foreground = pal.SecondaryTextBrush, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 0) });
        Children.Add(hero);

        // General
        Children.Add(SettingsUi.CreateSection(Localizer.T("General"),
            SettingsUi.CreateRow(Localizer.T("Theme"), SettingsUi.CreateCombo(
                [
                    (AppThemeMode.System, Localizer.T("System")),
                    (AppThemeMode.Dark, Localizer.T("Dark")),
                    (AppThemeMode.Light, Localizer.T("Light"))
                ],
                s.Theme,
                v => { s.Theme = v; ThemeManager.SetTheme(v); _store.Save(); _onAppearanceChanged(); }
            )),
            SettingsUi.CreateRow(Localizer.T("Language"), SettingsUi.CreateCombo(
                [
                    ("auto", Localizer.T("Automatic")),
                    ("zh-Hans", "中文 (简体)"),
                    ("en", "English")
                ],
                s.Language,
                v => { s.Language = v; Localizer.Language = v; _store.Save(); _onRestartUi(); }
            )),
            SettingsUi.CreateRow(Localizer.T("Temperature unit"), SettingsUi.CreateCombo(
                [
                    (TemperatureUnitMode.System, Localizer.T("System")),
                    (TemperatureUnitMode.Celsius, Localizer.T("Celsius")),
                    (TemperatureUnitMode.Fahrenheit, Localizer.T("Fahrenheit"))
                ],
                s.TemperatureUnit,
                v => { s.TemperatureUnit = v; _store.Save(); }
            )),
            SettingsUi.CreateRow(Localizer.T("Start at login"), SettingsUi.CreateToggle(
                LaunchAtLogin.IsEnabled,
                on => { s.StartAtLogin = on; LaunchAtLogin.SetEnabled(on); _store.Save(); }
            ))
        ));

        // Windows Status Bar & Tray
        var opacitySlider = new Slider { Minimum = 0.5, Maximum = 1.0, Value = s.StatusBarOpacity, Width = 140, TickFrequency = 0.05 };
        opacitySlider.ValueChanged += (_, e) =>
        {
            s.StatusBarOpacity = Math.Round(e.NewValue, 2);
            _store.Save();
            _onAppearanceChanged();
        };

        Children.Add(SettingsUi.CreateSection(Localizer.T("Status Bar"),
            SettingsUi.CreateRow(Localizer.T("Show floating status bar"), SettingsUi.CreateToggle(
                s.ShowStatusBar,
                on => { s.ShowStatusBar = on; _store.Save(); }
            )),
            SettingsUi.CreateRow(Localizer.T("Status bar position"), SettingsUi.CreateCombo(
                [
                    (StatusBarPosition.TopRight, Localizer.T("Top right")),
                    (StatusBarPosition.TopCenter, Localizer.T("Top center")),
                    (StatusBarPosition.TopLeft, Localizer.T("Top left")),
                    (StatusBarPosition.TaskbarOverlay, Localizer.T("Taskbar overlay")),
                    (StatusBarPosition.BottomRight, Localizer.T("Bottom right")),
                    (StatusBarPosition.Floating, Localizer.T("Free floating"))
                ],
                s.StatusBarPosition,
                v => { s.StatusBarPosition = v; _store.Save(); }
            )),
            SettingsUi.CreateRow(Localizer.T("Always on top"), SettingsUi.CreateToggle(
                s.StatusBarTopmost,
                on => { s.StatusBarTopmost = on; _store.Save(); _onAppearanceChanged(); }
            )),
            SettingsUi.CreateRow(Localizer.T("Hide on fullscreen"), SettingsUi.CreateToggle(
                s.StatusBarHideOnFullscreen,
                on => { s.StatusBarHideOnFullscreen = on; _store.Save(); }
            )),
            SettingsUi.CreateRow(Localizer.T("Opacity"), opacitySlider),
            SettingsUi.CreateRow(Localizer.T("Show tray icon"), SettingsUi.CreateToggle(
                s.ShowTrayIcon,
                on => { s.ShowTrayIcon = on; _store.Save(); }
            )),
            SettingsUi.CreateRow(Localizer.T("Tray icon style"), SettingsUi.CreateCombo(
                [
                    ("app", Localizer.T("App icon")),
                    ("cpu", Localizer.T("CPU live icon")),
                    ("ram", Localizer.T("RAM live icon"))
                ],
                s.TrayIconMode,
                v => { s.TrayIconMode = v; _store.Save(); }
            ))
        ));

        // Combined Modules (macOS Stats OneView)
        var orderStrip = BuildModuleOrderStrip();
        Children.Add(SettingsUi.CreateSection(Localizer.T("Combined modules"),
            SettingsUi.CreateRow(Localizer.T("Combined modules"), SettingsUi.CreateToggle(
                s.CombinedModules,
                on => { s.CombinedModules = on; _store.Save(); Build(); }
            )),
            SettingsUi.CreateRow(Localizer.T("Menu bar display"), SettingsUi.CreateCombo(
                [
                    (CombinedDisplayMode.Widgets, Localizer.T("Widgets")),
                    (CombinedDisplayMode.AppIcon, Localizer.T("App icon")),
                    (CombinedDisplayMode.MiniBars, Localizer.T("Mini bars")),
                    (CombinedDisplayMode.ConcentricRings, Localizer.T("Concentric rings")),
                    (CombinedDisplayMode.ArcDial, Localizer.T("Arc dial"))
                ],
                s.CombinedDisplay,
                v => { s.CombinedDisplay = v; _store.Save(); }
            )),
            orderStrip,
            SettingsUi.CreateRow(Localizer.T("Spacing"), SettingsUi.CreateCombo(
                Enumerable.Range(0, 9).Select(i => (i, i == 0 ? Localizer.T("None") : $"{i} px")),
                s.CombinedSpacing,
                v => { s.CombinedSpacing = v; _store.Save(); }
            )),
            SettingsUi.CreateRow(Localizer.T("Separator"), SettingsUi.CreateToggle(
                s.CombinedSeparator,
                on => { s.CombinedSeparator = on; _store.Save(); }
            )),
            SettingsUi.CreateRow(Localizer.T("Combined details"), SettingsUi.CreateToggle(
                s.CombinedPopup,
                on => { s.CombinedPopup = on; _store.Save(); }
            )),
            SettingsUi.CreateRow(Localizer.T("Alternate details on click"), SettingsUi.CreateToggle(
                s.CombinedAlternateDetails,
                on => { s.CombinedAlternateDetails = on; _store.Save(); }
            ))
        ));

        // Config Export / Import / Reset
        Children.Add(SettingsUi.CreateSection(Localizer.T("Settings"),
            SettingsUi.CreateRow(Localizer.T("Export settings"), SettingsUi.CreateActionButton(Localizer.T("Save"), () =>
            {
                var dlg = new SaveFileDialog { FileName = "StatsWindows.json", Filter = "JSON (*.json)|*.json" };
                if (dlg.ShowDialog() == true)
                    _store.ExportTo(dlg.FileName);
            })),
            SettingsUi.CreateRow(Localizer.T("Import settings"), SettingsUi.CreateActionButton(Localizer.T("Import"), () =>
            {
                var dlg = new OpenFileDialog { Filter = "JSON (*.json)|*.json" };
                if (dlg.ShowDialog() == true && _store.ImportFrom(dlg.FileName))
                {
                    Localizer.Language = _store.Current.Language;
                    ThemeManager.SetTheme(_store.Current.Theme);
                    _onRestartUi();
                }
            })),
            SettingsUi.CreateRow(Localizer.T("Reset settings"), SettingsUi.CreateActionButton(Localizer.T("Reset"), () =>
            {
                if (MessageBox.Show("Reset all Stats settings to default?", "Stats", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
                {
                    _store.Reset();
                    Localizer.Language = _store.Current.Language;
                    ThemeManager.SetTheme(_store.Current.Theme);
                    _onRestartUi();
                }
            }))
        ));

        // Stress Test (matching macOS Stats)
        var stressBtn = SettingsUi.CreateActionButton(
            _hub.StressTest.IsRunning ? Localizer.T("Stop") : Localizer.T("Run"),
            () => { },
            accent: _hub.StressTest.IsRunning);
        stressBtn.Click += (_, _) =>
        {
            if (_hub.StressTest.IsRunning) _hub.StressTest.Stop();
            else _hub.StressTest.Start();
            Build();
        };

        Children.Add(SettingsUi.CreateSection(Localizer.T("Stress tests"),
            SettingsUi.CreateRow(Localizer.T("CPU stress test"), stressBtn)
        ));
    }

    private WrapPanel BuildModuleOrderStrip()
    {
        var pal = ThemeManager.Current;
        var s = _store.Current;
        var wrap = new WrapPanel { Margin = new Thickness(0, 4, 0, 4) };

        var ordered = ModuleCatalog.All
            .OrderBy(d => s.GetModule(d.Type).Position)
            .ToList();

        for (var i = 0; i < ordered.Count; i++)
        {
            var idx = i;
            var desc = ordered[i];
            var enabled = s.GetModule(desc.Type).Enabled;
            var pill = new Border
            {
                Background = enabled ? pal.HoverBgBrush : Brushes.Transparent,
                BorderBrush = pal.BorderBrush,
                BorderThickness = new Thickness(0.9),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(8, 5, 8, 5),
                Margin = new Thickness(0, 3, 6, 3)
            };
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new TextBlock
            {
                Text = Localizer.T(desc.DefaultTitle),
                FontFamily = VectorIcons.UiFont,
                FontSize = 12.5,
                Foreground = enabled ? pal.PrimaryTextBrush : pal.TertiaryTextBrush,
                VerticalAlignment = VerticalAlignment.Center
            });
            if (idx > 0)
            {
                var leftBtn = new Button
                {
                    Content = VectorIcons.Create(IconKind.ChevronLeft, 12, pal.SecondaryTextBrush, 2.0),
                    Width = 18,
                    Height = 18,
                    Margin = new Thickness(5, 0, 0, 0),
                    Padding = new Thickness(0),
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    Cursor = System.Windows.Input.Cursors.Hand
                };
                leftBtn.Click += (_, _) => SwapPositions(ordered, idx, idx - 1);
                sp.Children.Add(leftBtn);
            }
            if (idx < ordered.Count - 1)
            {
                var rightBtn = new Button
                {
                    Content = VectorIcons.Create(IconKind.ChevronRight, 12, pal.SecondaryTextBrush, 2.0),
                    Width = 18,
                    Height = 18,
                    Margin = new Thickness(2, 0, 0, 0),
                    Padding = new Thickness(0),
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    Cursor = System.Windows.Input.Cursors.Hand
                };
                rightBtn.Click += (_, _) => SwapPositions(ordered, idx, idx + 1);
                sp.Children.Add(rightBtn);
            }
            pill.Child = sp;
            wrap.Children.Add(pill);
        }
        return wrap;
    }

    private void SwapPositions(List<ModuleDescriptor> ordered, int a, int b)
    {
        var s = _store.Current;
        var modA = s.GetModule(ordered[a].Type);
        var modB = s.GetModule(ordered[b].Type);
        (modA.Position, modB.Position) = (b, a);
        for (var i = 0; i < ordered.Count; i++)
        {
            if (i != a && i != b) s.GetModule(ordered[i].Type).Position = i;
        }
        _store.Save();
        Build();
    }
}
