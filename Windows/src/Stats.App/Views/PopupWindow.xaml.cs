using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using Stats.App.Resources;
using Stats.App.Services;
using Stats.Core.Localization;
using Stats.Core.Models;

namespace Stats.App.Views;

public interface IPopupContent
{
    ModuleType Module { get; }
    void Refresh(TelemetryHub hub);
    void ApplyTheme();
}

public partial class PopupWindow : Window
{
    private readonly TelemetryHub _hub;
    private IPopupContent? _content;
    private bool _isPinned;

    public ModuleType? CurrentModule => _content?.Module;

    public event Action<ModuleType?>? OpenSettingsRequested;

    public PopupWindow(TelemetryHub hub)
    {
        InitializeComponent();
        _hub = hub;

        HeaderBar.MouseLeftButtonDown += (_, e) =>
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                _isPinned = true;
                UpdateHeaderLeftIcon();
                try { DragMove(); } catch { }
            }
        };

        Deactivated += (_, _) =>
        {
            if (!_isPinned && IsVisible)
                HidePopup();
        };

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
                HidePopup();
        };
    }

    public void ShowForModule(IPopupContent content, Rect anchorRect)
    {
        _content = content;
        _isPinned = false;
        BodyHost.Content = content;
        TitleLabel.Text = Localizer.T(content.Module == ModuleType.Combined
            ? "Combined modules"
            : ModuleCatalog.Get(content.Module).DefaultTitle);

        ApplyTheme();
        UpdateHeaderLeftIcon();

        _hub.ActivePopupModule = content.Module;
        if (content.Module != ModuleType.Combined)
            _hub.ForcePollModule(content.Module);
        content.Refresh(_hub);

        var wa = SystemParameters.WorkArea;
        BodyScroll.MaxHeight = Math.Max(300, wa.Height - 100);

        UpdateLayout();
        var estW = Width;
        var estH = ActualHeight > 46 ? ActualHeight : 460;

        var x = anchorRect.Left + (anchorRect.Width - estW) / 2;
        x = Math.Clamp(x, wa.Left + 4, wa.Right - estW - 4);

        var spaceBelow = wa.Bottom - anchorRect.Bottom;
        var y = spaceBelow >= Math.Min(estH, 340) || anchorRect.Top < wa.Height * 0.45
            ? anchorRect.Bottom + 5
            : Math.Max(wa.Top + 4, anchorRect.Top - estH - 5);

        Left = x;
        Top = y;

        Show();
        Activate();

        Dispatcher.BeginInvoke(() =>
        {
            if (!IsVisible || _isPinned) return;
            var h = ActualHeight;
            if (Top + h > wa.Bottom - 4)
            {
                Top = anchorRect.Top - h - 5 >= wa.Top + 4
                    ? anchorRect.Top - h - 5
                    : Math.Max(wa.Top + 4, wa.Bottom - h - 4);
            }
        });
    }

    public void HidePopup()
    {
        _isPinned = false;
        _hub.ActivePopupModule = null;
        Hide();
    }

    public void RefreshIfVisible(ModuleType changedModule)
    {
        if (!IsVisible || _content is null) return;
        if (_content.Module == changedModule || _content.Module == ModuleType.Combined)
            _content.Refresh(_hub);
    }

    public void ApplyTheme()
    {
        var pal = ThemeManager.Current;
        OuterFrame.Background = pal.WindowBgBrush;
        OuterFrame.BorderBrush = pal.BorderBrush;
        HeaderDivider.Background = pal.BorderBrush;
        TitleLabel.Foreground = pal.PrimaryTextBrush;

        RightSettingsBtn.Content = VectorIcons.Create(IconKind.Settings, 17, pal.SecondaryTextBrush, 1.75);
        RightSettingsBtn.ToolTip = Localizer.T("Open module settings");
        UpdateHeaderLeftIcon();
        _content?.ApplyTheme();
    }

    private void UpdateHeaderLeftIcon()
    {
        var pal = ThemeManager.Current;
        if (_isPinned)
        {
            LeftActionBtn.Content = VectorIcons.Create(IconKind.Close, 16, pal.SecondaryTextBrush, 2.0);
            LeftActionBtn.ToolTip = Localizer.T("Close");
        }
        else if (_content?.Module == ModuleType.Clock)
        {
            LeftActionBtn.Content = VectorIcons.Create(IconKind.Calendar, 17, pal.SecondaryTextBrush, 1.75);
            LeftActionBtn.ToolTip = Localizer.T("Calendar");
        }
        else
        {
            LeftActionBtn.Content = VectorIcons.Create(IconKind.Activity, 17, pal.SecondaryTextBrush, 1.85);
            LeftActionBtn.ToolTip = Localizer.T("Open Task Manager");
        }
    }

    private void LeftActionBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_isPinned)
        {
            HidePopup();
            return;
        }

        try
        {
            if (_content?.Module == ModuleType.Clock)
                Process.Start(new ProcessStartInfo("ms-clock:") { UseShellExecute = true });
            else
                Process.Start(new ProcessStartInfo("taskmgr.exe") { UseShellExecute = true });
        }
        catch { }

        HidePopup();
    }

    private void RightSettingsBtn_Click(object sender, RoutedEventArgs e)
    {
        var mod = _content?.Module == ModuleType.Combined ? null : _content?.Module;
        HidePopup();
        OpenSettingsRequested?.Invoke(mod);
    }
}
