using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Stats.App.Resources;
using Stats.App.Services;
using Stats.App.Views.Settings;
using Stats.Core.Localization;
using Stats.Core.Models;
using Stats.Core.Settings;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;

namespace Stats.App.Views;

public partial class SettingsWindow : Window
{
    private readonly TelemetryHub _hub;
    private readonly SettingsStore _store;
    private string _activePage = "Dashboard";
    private DashboardPage? _dashboardPage;

    public event Action? AppearanceChanged;
    public event Action? FullUiRefreshRequested;
    public event Action? ToggleStatusBarRequested;
    public event Action? TogglePauseRequested;
    public event Action? QuitRequested;

    public SettingsWindow(TelemetryHub hub, SettingsStore store)
    {
        InitializeComponent();
        _hub = hub;
        _store = store;

        SourceInitialized += (_, _) => ThemeManager.ApplyWindowChrome(this);
        Loaded += (_, _) =>
        {
            ApplyTheme();
            OpenPage(_activePage);
        };
        Closing += (_, e) =>
        {
            e.Cancel = true;
            _hub.SettingsWindowOpen = false;
            Hide();
        };
    }

    public void OpenModule(ModuleType? module)
    {
        _hub.SettingsWindowOpen = true;
        var pageKey = module.HasValue ? module.Value.ToString() : "Dashboard";
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        OpenPage(pageKey);
    }

    public void OpenAppSettings()
    {
        _hub.SettingsWindowOpen = true;
        Show();
        Activate();
        OpenPage("Settings");
    }

    public void ApplyTheme()
    {
        ThemeManager.ApplyWindowChrome(this);
        var pal = ThemeManager.Current;
        Background = pal.WindowBgBrush;
        RootGrid.Background = pal.WindowBgBrush;
        SidebarContainer.Background = pal.SidebarBgBrush;
        SplitDivider.Background = pal.BorderBrush;
        SidebarBottomDivider.Background = pal.BorderBrush;
        TopDivider.Background = pal.BorderBrush;
        PageTitleText.Foreground = pal.PrimaryTextBrush;

        AppSettingsBtn.Content = VectorIcons.Create(IconKind.Settings, 18, pal.SecondaryTextBrush, 1.8);
        ToggleBarBtn.Content = VectorIcons.Create(IconKind.StatusBar, 18, pal.SecondaryTextBrush, 1.8);
        PauseBtn.Content = VectorIcons.Create(_store.Current.Paused ? IconKind.Play : IconKind.Pause, 17, pal.SecondaryTextBrush, 1.9);
        QuitBtn.Content = VectorIcons.Create(IconKind.Power, 18, pal.SecondaryTextBrush, 1.85);

        AppSettingsBtn.ToolTip = Localizer.T("Settings");
        ToggleBarBtn.ToolTip = Localizer.T("Show floating status bar");
        PauseBtn.ToolTip = Localizer.T(_store.Current.Paused ? "Resume Stats" : "Pause Stats");
        QuitBtn.ToolTip = Localizer.T("Quit Stats");

        RebuildSidebar();
        OpenPage(_activePage);
    }

    private void RebuildSidebar()
    {
        SidebarList.Children.Clear();
        AddSidebarItem("Dashboard", IconKind.Dashboard, Localizer.T("Dashboard"), null);

        SidebarList.Children.Add(new Border
        {
            Height = 1,
            Background = ThemeManager.Current.BorderBrush,
            Margin = new Thickness(8, 8, 8, 8)
        });

        foreach (var desc in ModuleCatalog.All)
        {
            var enabled = _store.Current.GetModule(desc.Type).Enabled;
            AddSidebarItem(desc.Type.ToString(), VectorIcons.ForModule(desc.Type), Localizer.T(desc.DefaultTitle), enabled);
        }
    }

    private void AddSidebarItem(string pageKey, IconKind iconKind, string label, bool? moduleEnabled)
    {
        var pal = ThemeManager.Current;
        var isSelected = _activePage == pageKey;

        var row = new Border
        {
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 9, 12, 9),
            Margin = new Thickness(0, 1.5, 0, 1.5),
            Background = isSelected ? pal.SelectedBgBrush : Brushes.Transparent,
            Cursor = Cursors.Hand
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var ico = VectorIcons.Create(iconKind, 17.5, isSelected ? Brushes.White : pal.SecondaryTextBrush, 1.8);
        if (ico is FrameworkElement fe)
        {
            fe.HorizontalAlignment = HorizontalAlignment.Left;
            fe.VerticalAlignment = VerticalAlignment.Center;
        }
        var txt = new TextBlock
        {
            Text = label,
            FontFamily = VectorIcons.UiFont,
            FontSize = 14,
            FontWeight = isSelected ? FontWeights.SemiBold : FontWeights.Normal,
            Foreground = isSelected ? Brushes.White : pal.PrimaryTextBrush,
            VerticalAlignment = VerticalAlignment.Center
        };

        Grid.SetColumn(ico, 0);
        Grid.SetColumn(txt, 1);
        grid.Children.Add(ico);
        grid.Children.Add(txt);

        if (moduleEnabled.HasValue)
        {
            var dot = new Border
            {
                Width = 8,
                Height = 8,
                CornerRadius = new CornerRadius(4),
                VerticalAlignment = VerticalAlignment.Center,
                Background = moduleEnabled.Value
                    ? (isSelected ? Brushes.White : new SolidColorBrush(Color.FromRgb(48, 209, 88)))
                    : new SolidColorBrush(Color.FromArgb(65, 142, 142, 150))
            };
            Grid.SetColumn(dot, 2);
            grid.Children.Add(dot);
        }

        row.Child = grid;
        row.MouseEnter += (_, _) => { if (!isSelected) row.Background = pal.HoverBgBrush; };
        row.MouseLeave += (_, _) => { if (!isSelected) row.Background = Brushes.Transparent; };
        row.MouseLeftButtonUp += (_, _) => OpenPage(pageKey);

        SidebarList.Children.Add(row);
    }

    private void OpenPage(string pageKey)
    {
        _activePage = pageKey;
        RebuildSidebar();
        HeaderToggleHost.Content = null;

        if (pageKey == "Dashboard")
        {
            PageTitleText.Text = Localizer.T("Dashboard");
            _dashboardPage ??= new DashboardPage(_hub);
            _dashboardPage.Build();
            PageHost.Content = _dashboardPage;
            return;
        }

        if (pageKey == "Settings")
        {
            PageTitleText.Text = Localizer.T("Settings");
            PageHost.Content = new AppSettingsPage(
                _hub,
                _store,
                () => AppearanceChanged?.Invoke(),
                () => FullUiRefreshRequested?.Invoke());
            return;
        }

        if (Enum.TryParse<ModuleType>(pageKey, out var modType))
        {
            var desc = ModuleCatalog.Get(modType);
            var mod = _store.Current.GetModule(modType);
            PageTitleText.Text = Localizer.T(desc.DefaultTitle);

            HeaderToggleHost.Content = SettingsUi.CreateToggle(mod.Enabled, enabled =>
            {
                mod.Enabled = enabled;
                _store.Save();
                RebuildSidebar();
                if (enabled) _hub.ForcePollModule(modType);
            });

            PageHost.Content = new ModuleSettingsPage(modType, _hub, _store);
        }
    }

    private void AppSettingsBtn_Click(object sender, RoutedEventArgs e) => OpenPage("Settings");
    private void ToggleBarBtn_Click(object sender, RoutedEventArgs e) => ToggleStatusBarRequested?.Invoke();
    private void PauseBtn_Click(object sender, RoutedEventArgs e) => TogglePauseRequested?.Invoke();
    private void QuitBtn_Click(object sender, RoutedEventArgs e) => QuitRequested?.Invoke();
}
