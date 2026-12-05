using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Stats.App.Resources;
using Stats.App.Services;
using Stats.App.Views.Settings;
using Stats.Core.Helpers;
using Stats.Core.Localization;
using Stats.Core.Models;
using Stats.Core.Settings;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;

namespace Stats.App.Views;

public partial class SetupWizardWindow : Window
{
    private readonly SettingsStore _store;
    private int _step;
    private string _selectedPreset = "Recommended";

    public SetupWizardWindow(SettingsStore store)
    {
        InitializeComponent();
        _store = store;
        SourceInitialized += (_, _) => ThemeManager.ApplyWindowChrome(this);
        Loaded += (_, _) => RenderStep();
    }

    private void RenderStep()
    {
        var pal = ThemeManager.Current;
        Background = pal.WindowBgBrush;
        RootGrid.Background = pal.WindowBgBrush;
        FooterDivider.Background = pal.BorderBrush;
        StepIndicator.Foreground = pal.SecondaryTextBrush;
        StepIndicator.Text = $"{_step + 1} / 4";

        PrevBtn.Content = Localizer.T("Previous");
        PrevBtn.IsEnabled = _step > 0;
        PrevBtn.Background = pal.HoverBgBrush;
        PrevBtn.Foreground = pal.PrimaryTextBrush;
        PrevBtn.BorderBrush = pal.BorderBrush;

        NextBtn.Content = _step == 3 ? Localizer.T("Finish") : Localizer.T("Next");
        NextBtn.Background = pal.AccentBrush;
        NextBtn.Foreground = Brushes.White;
        NextBtn.BorderThickness = new Thickness(0);
        NextBtn.FontWeight = FontWeights.SemiBold;

        StepHost.Content = _step switch
        {
            0 => BuildWelcomeStep(),
            1 => BuildPresetStep(),
            2 => BuildPlacementStep(),
            _ => BuildFinishStep()
        };
    }

    private UIElement BuildWelcomeStep()
    {
        var pal = ThemeManager.Current;
        var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        var badge = VectorIcons.CreateBrandEmblem(88);
        if (badge is FrameworkElement fe)
        {
            fe.HorizontalAlignment = HorizontalAlignment.Center;
            fe.Margin = new Thickness(0, 0, 0, 20);
        }
        sp.Children.Add(badge);
        sp.Children.Add(new TextBlock
        {
            Text = Localizer.T("Welcome to Stats"),
            FontFamily = VectorIcons.DisplayFont,
            FontSize = 24,
            FontWeight = FontWeights.SemiBold,
            Foreground = pal.PrimaryTextBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 10)
        });
        sp.Children.Add(new TextBlock
        {
            Text = Localizer.T("Setup subtitle"),
            FontFamily = VectorIcons.UiFont,
            FontSize = 14.5,
            Foreground = pal.SecondaryTextBrush,
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            MaxWidth = 500
        });
        return sp;
    }

    private UIElement BuildPresetStep()
    {
        var pal = ThemeManager.Current;
        var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        sp.Children.Add(new TextBlock
        {
            Text = Localizer.T("Select preset"),
            FontFamily = VectorIcons.DisplayFont,
            FontSize = 20,
            FontWeight = FontWeights.SemiBold,
            Foreground = pal.PrimaryTextBrush,
            Margin = new Thickness(0, 0, 0, 16)
        });

        (string Key, string LabelKey)[] presets =
        [
            ("Default", "Preset Default"),
            ("Basic", "Preset Basic"),
            ("Recommended", "Preset Recommended"),
            ("Extended", "Preset Extended"),
            ("All", "Preset All")
        ];

        foreach (var (key, labelKey) in presets)
        {
            var active = _selectedPreset == key;
            var card = new Border
            {
                Background = active ? pal.HoverBgBrush : pal.CardBgBrush,
                BorderBrush = active ? pal.AccentBrush : pal.BorderBrush,
                BorderThickness = new Thickness(active ? 1.6 : 0.9),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(14, 11, 14, 11),
                Margin = new Thickness(0, 0, 0, 9),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var radio = new Border
            {
                Width = 16,
                Height = 16,
                CornerRadius = new CornerRadius(8),
                BorderBrush = active ? pal.AccentBrush : pal.SecondaryTextBrush,
                BorderThickness = new Thickness(active ? 5 : 1.5),
                Margin = new Thickness(0, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            row.Children.Add(radio);
            row.Children.Add(new TextBlock
            {
                Text = Localizer.T(labelKey),
                FontFamily = VectorIcons.UiFont,
                FontSize = 14,
                FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = pal.PrimaryTextBrush,
                VerticalAlignment = VerticalAlignment.Center
            });
            card.Child = row;
            card.MouseLeftButtonUp += (_, _) =>
            {
                _selectedPreset = key;
                RenderStep();
            };
            sp.Children.Add(card);
        }

        return sp;
    }

    private UIElement BuildPlacementStep()
    {
        var s = _store.Current;
        var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        sp.Children.Add(new TextBlock
        {
            Text = Localizer.T("Status Bar") + " & " + Localizer.T("General"),
            FontSize = 18,
            FontWeight = FontWeights.SemiBold,
            Foreground = ThemeManager.Current.PrimaryTextBrush,
            Margin = new Thickness(0, 0, 0, 14)
        });

        sp.Children.Add(SettingsUi.CreateSection(null,
            SettingsUi.CreateRow(Localizer.T("Status bar position"), SettingsUi.CreateCombo(
                [
                    (StatusBarPosition.TopRight, Localizer.T("Top right")),
                    (StatusBarPosition.TopCenter, Localizer.T("Top center")),
                    (StatusBarPosition.TopLeft, Localizer.T("Top left")),
                    (StatusBarPosition.TaskbarOverlay, Localizer.T("Taskbar overlay")),
                    (StatusBarPosition.BottomRight, Localizer.T("Bottom right"))
                ],
                s.StatusBarPosition,
                v => s.StatusBarPosition = v
            )),
            SettingsUi.CreateRow(Localizer.T("Theme"), SettingsUi.CreateCombo(
                [
                    (AppThemeMode.System, Localizer.T("System")),
                    (AppThemeMode.Dark, Localizer.T("Dark")),
                    (AppThemeMode.Light, Localizer.T("Light"))
                ],
                s.Theme,
                v => { s.Theme = v; ThemeManager.SetTheme(v); RenderStep(); }
            )),
            SettingsUi.CreateRow(Localizer.T("Start at login"), SettingsUi.CreateToggle(
                s.StartAtLogin,
                on => { s.StartAtLogin = on; LaunchAtLogin.SetEnabled(on); }
            ))
        ));

        return sp;
    }

    private UIElement BuildFinishStep()
    {
        var pal = ThemeManager.Current;
        var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        var checkBadge = new Border
        {
            Width = 72,
            Height = 72,
            CornerRadius = new CornerRadius(36),
            Background = new SolidColorBrush(Color.FromRgb(48, 209, 88)),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 18),
            Child = VectorIcons.Create(IconKind.Check, 36, Brushes.White, 2.6)
        };
        sp.Children.Add(checkBadge);
        sp.Children.Add(new TextBlock
        {
            Text = Localizer.T("Ready to monitor"),
            FontFamily = VectorIcons.DisplayFont,
            FontSize = 22,
            FontWeight = FontWeights.SemiBold,
            Foreground = pal.PrimaryTextBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 10)
        });
        sp.Children.Add(new TextBlock
        {
            Text = Localizer.T("Setup ready desc"),
            FontFamily = VectorIcons.UiFont,
            FontSize = 14.5,
            Foreground = pal.SecondaryTextBrush,
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            MaxWidth = 480
        });
        return sp;
    }

    private void PrevBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_step > 0) { _step--; RenderStep(); }
    }

    private void NextBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_step < 3)
        {
            _step++;
            RenderStep();
        }
        else
        {
            _store.Current.ApplyPreset(_selectedPreset);
            _store.Current.FirstRunCompleted = true;
            _store.Save();
            DialogResult = true;
            Close();
        }
    }
}
