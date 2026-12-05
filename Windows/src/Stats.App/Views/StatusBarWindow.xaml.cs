using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Stats.App.Controls.Widgets;
using Stats.App.Resources;
using Stats.App.Services;
using Stats.Core.Localization;
using Stats.Core.Models;
using Stats.Core.Settings;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using Point = System.Windows.Point;
using FormsScreen = System.Windows.Forms.Screen;

namespace Stats.App.Views;

public partial class StatusBarWindow : Window
{
    private readonly TelemetryHub _hub;
    private readonly SettingsStore _store;
    private readonly List<StatusWidgetBase> _activeWidgets = [];
    private CombinedSummaryWidget? _combinedSummary;
    private readonly DispatcherTimer _fullscreenTimer;
    private bool _hiddenForFullscreen;
    private bool _isDragging;

    public event Action<ModuleType, Rect>? ModuleClicked;
    public event Action<ModuleType?>? OpenSettingsRequested;
    public event Action? TogglePauseRequested;
    public event Action? QuitRequested;

    public StatusBarWindow(TelemetryHub hub, SettingsStore store)
    {
        InitializeComponent();
        _hub = hub;
        _store = store;

        Loaded += (_, _) =>
        {
            ApplyWindowToolStyle();
            ApplyTheme();
            RebuildWidgets();
            ApplyPosition();
        };

        SizeChanged += (_, _) =>
        {
            if (!_isDragging) ApplyPosition();
        };

        _fullscreenTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _fullscreenTimer.Tick += (_, _) => CheckFullscreenAutoHide();
        _fullscreenTimer.Start();

        BuildContextMenu();
    }

    public void ApplyTheme()
    {
        var pal = ThemeManager.Current;
        BarContainer.Background = pal.StatusBarBgBrush;
        BarContainer.BorderBrush = pal.BorderBrush;
        BarContainer.Opacity = Math.Clamp(_store.Current.StatusBarOpacity, 0.4, 1.0);
        Topmost = _store.Current.StatusBarTopmost;
        BuildContextMenu();
        RefreshAllWidgets();
    }

    public void RebuildWidgets()
    {
        ItemsPanel.Children.Clear();
        _activeWidgets.Clear();
        _combinedSummary = null;

        var s = _store.Current;
        var pal = ThemeManager.Current;

        // Smooth 6-dot drag grip on the left
        var grip = new Border
        {
            Width = 14,
            Height = 24,
            Margin = new Thickness(0, 0, 4, 0),
            Background = Brushes.Transparent,
            Cursor = Cursors.SizeAll,
            ToolTip = Localizer.T("Free floating"),
            Child = VectorIcons.CreateDragGrip(pal.TertiaryTextBrush)
        };
        grip.MouseLeftButtonDown += OnDragHandleMouseDown;
        ItemsPanel.Children.Add(grip);

        if (s.Paused)
        {
            var pausedChip = CreateClickableContainer(ModuleType.Combined, isCombinedTarget: true);
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 0) };
            sp.Children.Add(VectorIcons.Create(IconKind.Pause, 13, pal.SecondaryTextBrush, 2.0));
            sp.Children.Add(new TextBlock
            {
                Text = "Stats",
                FontFamily = VectorIcons.UiFont,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = pal.SecondaryTextBrush,
                Margin = new Thickness(5, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            pausedChip.Child = sp;
            ItemsPanel.Children.Add(pausedChip);
            ApplyPosition();
            return;
        }

        var enabledModules = ModuleCatalog.All
            .Where(d => s.GetModule(d.Type).Enabled)
            .OrderBy(d => s.GetModule(d.Type).Position)
            .ToList();

        if (enabledModules.Count == 0)
        {
            var emptyBtn = CreateClickableContainer(ModuleType.Combined, isCombinedTarget: true);
            emptyBtn.Child = new TextBlock
            {
                Text = "Stats",
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = pal.PrimaryTextBrush,
                Margin = new Thickness(6, 2, 6, 2)
            };
            ItemsPanel.Children.Add(emptyBtn);
            ApplyPosition();
            return;
        }

        if (s.CombinedModules && s.CombinedDisplay != CombinedDisplayMode.Widgets)
        {
            _combinedSummary = new CombinedSummaryWidget();
            var container = CreateClickableContainer(ModuleType.Combined, isCombinedTarget: true);
            container.Child = _combinedSummary;
            ItemsPanel.Children.Add(container);
            _combinedSummary.Refresh(_hub, s);
            ApplyPosition();
            return;
        }

        for (var i = 0; i < enabledModules.Count; i++)
        {
            var desc = enabledModules[i];
            var modCfg = s.GetModule(desc.Type);
            var widgets = modCfg.ActiveWidgets.Count > 0 ? modCfg.ActiveWidgets : [desc.DefaultWidget];

            if (i > 0)
            {
                var spacing = s.CombinedModules ? Math.Max(0, s.CombinedSpacing) : 3;
                if (s.CombinedModules && s.CombinedSeparator)
                {
                    ItemsPanel.Children.Add(new Border
                    {
                        Width = 1,
                        Height = 14,
                        Margin = new Thickness(spacing, 0, spacing, 0),
                        Background = pal.BorderBrush,
                        VerticalAlignment = VerticalAlignment.Center
                    });
                }
                else if (spacing > 0)
                {
                    ItemsPanel.Children.Add(new Border { Width = spacing });
                }
            }

            var moduleStrip = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            foreach (var wt in widgets)
            {
                var w = WidgetViewFactory.Create(desc.Type, wt);
                w.Margin = new Thickness(2, 0, 2, 0);
                _activeWidgets.Add(w);
                moduleStrip.Children.Add(w);
            }

            var clickable = CreateClickableContainer(desc.Type, isCombinedTarget: s.CombinedModules && s.CombinedPopup);
            clickable.ToolTip = Localizer.T(desc.DefaultTitle);
            clickable.Child = moduleStrip;
            ItemsPanel.Children.Add(clickable);
        }

        RefreshAllWidgets();
        ApplyPosition();
    }

    private Border CreateClickableContainer(ModuleType module, bool isCombinedTarget)
    {
        var border = new Border
        {
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(3, 1, 3, 1),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand
        };

        border.MouseEnter += (_, _) => border.Background = ThemeManager.Current.HoverBgBrush;
        border.MouseLeave += (_, _) => border.Background = Brushes.Transparent;
        border.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            var target = module;
            var s = _store.Current;
            if (s.Paused)
            {
                OpenSettingsRequested?.Invoke(null);
                return;
            }

            if (s.CombinedModules)
            {
                var altHeld = (Keyboard.Modifiers & ModifierKeys.Alt) != 0 && s.CombinedAlternateDetails;
                if (s.CombinedDisplay != CombinedDisplayMode.Widgets)
                {
                    target = ModuleType.Combined;
                }
                else
                {
                    var openCombined = isCombinedTarget ^ altHeld;
                    target = openCombined ? ModuleType.Combined : module;
                }
            }

            var topLeft = border.PointToScreen(new Point(0, 0));
            var dpi = VisualTreeHelper.GetDpi(this);
            var anchor = new Rect(
                topLeft.X / dpi.DpiScaleX,
                topLeft.Y / dpi.DpiScaleY,
                border.ActualWidth,
                border.ActualHeight);

            ModuleClicked?.Invoke(target, anchor);
        };

        return border;
    }

    public void RefreshModule(ModuleType type)
    {
        var s = _store.Current;
        foreach (var w in _activeWidgets)
        {
            if (w.Module == type)
                w.Refresh(_hub, s);
        }
        _combinedSummary?.Refresh(_hub, s);
    }

    public void RefreshAllWidgets()
    {
        var s = _store.Current;
        foreach (var w in _activeWidgets)
            w.Refresh(_hub, s);
        _combinedSummary?.Refresh(_hub, s);
    }

    public void ApplyPosition()
    {
        if (ActualWidth <= 0 || ActualHeight <= 0) return;
        var s = _store.Current;
        var wa = SystemParameters.WorkArea;
        var screenH = SystemParameters.PrimaryScreenHeight;
        var screenW = SystemParameters.PrimaryScreenWidth;

        switch (s.StatusBarPosition)
        {
            case StatusBarPosition.TopRight:
                Left = wa.Right - ActualWidth - 10;
                Top = wa.Top + 6;
                break;
            case StatusBarPosition.TopCenter:
                Left = wa.Left + (wa.Width - ActualWidth) / 2;
                Top = wa.Top + 6;
                break;
            case StatusBarPosition.TopLeft:
                Left = wa.Left + 10;
                Top = wa.Top + 6;
                break;
            case StatusBarPosition.TaskbarOverlay:
                Left = screenW - ActualWidth - 190;
                var tbHeight = Math.Max(40, screenH - wa.Bottom);
                Top = wa.Bottom + Math.Max(0, (tbHeight - ActualHeight) / 2);
                break;
            case StatusBarPosition.BottomRight:
                Left = wa.Right - ActualWidth - 10;
                Top = wa.Bottom - ActualHeight - 6;
                break;
            case StatusBarPosition.Floating:
                Left = Math.Clamp(s.StatusBarX, wa.Left - 20, wa.Right - 40);
                Top = Math.Clamp(s.StatusBarY, wa.Top - 10, screenH - 30);
                break;
        }
    }

    private void OnDragHandleMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed) return;
        _isDragging = true;
        try
        {
            DragMove();
            _store.Current.StatusBarPosition = StatusBarPosition.Floating;
            _store.Current.StatusBarX = Left;
            _store.Current.StatusBarY = Top;
            _store.Save();
        }
        catch { }
        finally
        {
            _isDragging = false;
        }
    }

    private void BuildContextMenu()
    {
        var menu = new ContextMenu();
        var s = _store.Current;

        var openPortal = new MenuItem { Header = Localizer.T("Combined modules") };
        openPortal.Click += (_, _) =>
        {
            var anchor = new Rect(Left, Top, ActualWidth, ActualHeight);
            ModuleClicked?.Invoke(ModuleType.Combined, anchor);
        };
        menu.Items.Add(openPortal);

        var openSettings = new MenuItem { Header = Localizer.T("Settings") };
        openSettings.Click += (_, _) => OpenSettingsRequested?.Invoke(null);
        menu.Items.Add(openSettings);

        menu.Items.Add(new Separator());

        var posMenu = new MenuItem { Header = Localizer.T("Status bar position") };
        void AddPos(string labelKey, StatusBarPosition pos)
        {
            var mi = new MenuItem { Header = Localizer.T(labelKey), IsChecked = s.StatusBarPosition == pos };
            mi.Click += (_, _) =>
            {
                _store.Current.StatusBarPosition = pos;
                _store.Save();
                ApplyPosition();
            };
            posMenu.Items.Add(mi);
        }
        AddPos("Top right", StatusBarPosition.TopRight);
        AddPos("Top center", StatusBarPosition.TopCenter);
        AddPos("Top left", StatusBarPosition.TopLeft);
        AddPos("Taskbar overlay", StatusBarPosition.TaskbarOverlay);
        AddPos("Bottom right", StatusBarPosition.BottomRight);
        AddPos("Free floating", StatusBarPosition.Floating);
        menu.Items.Add(posMenu);

        var combinedItem = new MenuItem
        {
            Header = Localizer.T("Combined modules"),
            IsChecked = s.CombinedModules
        };
        combinedItem.Click += (_, _) =>
        {
            _store.Current.CombinedModules = !_store.Current.CombinedModules;
            _store.Save();
        };
        menu.Items.Add(combinedItem);

        var pauseItem = new MenuItem { Header = Localizer.T(s.Paused ? "Resume Stats" : "Pause Stats") };
        pauseItem.Click += (_, _) => TogglePauseRequested?.Invoke();
        menu.Items.Add(pauseItem);

        menu.Items.Add(new Separator());

        var quitItem = new MenuItem { Header = Localizer.T("Quit Stats") };
        quitItem.Click += (_, _) => QuitRequested?.Invoke();
        menu.Items.Add(quitItem);

        BarContainer.ContextMenu = menu;
    }

    private void CheckFullscreenAutoHide()
    {
        if (!_store.Current.ShowStatusBar) return;
        if (!_store.Current.StatusBarHideOnFullscreen)
        {
            if (_hiddenForFullscreen)
            {
                _hiddenForFullscreen = false;
                Show();
            }
            return;
        }

        var fg = GetForegroundWindow();
        if (fg == IntPtr.Zero || fg == new WindowInteropHelper(this).Handle) return;

        // Ignore desktop/shell windows
        var cls = new System.Text.StringBuilder(64);
        GetClassName(fg, cls, cls.Capacity);
        var clsName = cls.ToString();
        if (clsName is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd")
        {
            if (_hiddenForFullscreen) { _hiddenForFullscreen = false; Show(); }
            return;
        }

        if (GetWindowRect(fg, out var r))
        {
            var screen = FormsScreen.FromHandle(fg).Bounds;
            var isFullscreen = r.Left <= screen.Left && r.Top <= screen.Top && r.Right >= screen.Right && r.Bottom >= screen.Bottom;
            if (isFullscreen && !_hiddenForFullscreen)
            {
                _hiddenForFullscreen = true;
                Hide();
            }
            else if (!isFullscreen && _hiddenForFullscreen)
            {
                _hiddenForFullscreen = false;
                Show();
            }
        }
    }

    private void ApplyWindowToolStyle()
    {
        // Hide from Alt+Tab switcher using WS_EX_TOOLWINDOW
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;
        var ex = GetWindowLong(hwnd, -20);
        SetWindowLong(hwnd, -20, ex | 0x00000080);
    }

    protected override void OnClosed(EventArgs e)
    {
        _fullscreenTimer.Stop();
        base.OnClosed(e);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder lpClassName, int nMaxCount);
    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
}
