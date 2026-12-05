using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using Stats.Core.Models;
using Color = System.Windows.Media.Color;
using Brush = System.Windows.Media.Brush;

namespace Stats.App.Services;

public sealed class ThemePalette
{
    public bool IsDark { get; init; }
    public Color AccentColor { get; init; }
    public Color WindowBg { get; init; }
    public Color SidebarBg { get; init; }
    public Color StatusBarBg { get; init; }
    public Color CardBg { get; init; }
    public Color HoverBg { get; init; }
    public Color SelectedBg { get; init; }
    public Color BorderColor { get; init; }
    public Color PrimaryText { get; init; }
    public Color SecondaryText { get; init; }
    public Color TertiaryText { get; init; }
    public Color TrackBg { get; init; }

    public SolidColorBrush AccentBrush => Freeze(new SolidColorBrush(AccentColor));
    public SolidColorBrush WindowBgBrush => Freeze(new SolidColorBrush(WindowBg));
    public SolidColorBrush SidebarBgBrush => Freeze(new SolidColorBrush(SidebarBg));
    public SolidColorBrush StatusBarBgBrush => Freeze(new SolidColorBrush(StatusBarBg));
    public SolidColorBrush CardBgBrush => Freeze(new SolidColorBrush(CardBg));
    public SolidColorBrush HoverBgBrush => Freeze(new SolidColorBrush(HoverBg));
    public SolidColorBrush SelectedBgBrush => Freeze(new SolidColorBrush(SelectedBg));
    public SolidColorBrush BorderBrush => Freeze(new SolidColorBrush(BorderColor));
    public SolidColorBrush PrimaryTextBrush => Freeze(new SolidColorBrush(PrimaryText));
    public SolidColorBrush SecondaryTextBrush => Freeze(new SolidColorBrush(SecondaryText));
    public SolidColorBrush TertiaryTextBrush => Freeze(new SolidColorBrush(TertiaryText));
    public SolidColorBrush TrackBgBrush => Freeze(new SolidColorBrush(TrackBg));

    public RgbColor AccentRgb => new(AccentColor.R, AccentColor.G, AccentColor.B);
    public RgbColor ForegroundRgb => new(PrimaryText.R, PrimaryText.G, PrimaryText.B);

    private static SolidColorBrush Freeze(SolidColorBrush b)
    {
        b.Freeze();
        return b;
    }
}

public static class ThemeManager
{
    private static AppThemeMode _mode = AppThemeMode.System;
    public static ThemePalette Current { get; private set; } = BuildPalette(AppThemeMode.System);
    public static event Action? ThemeChanged;

    public static void SetTheme(AppThemeMode mode)
    {
        _mode = mode;
        Current = BuildPalette(mode);
        SyncApplicationResources();
        ThemeChanged?.Invoke();
    }

    public static void RefreshSystemTheme()
    {
        if (_mode == AppThemeMode.System)
        {
            Current = BuildPalette(AppThemeMode.System);
            SyncApplicationResources();
            ThemeChanged?.Invoke();
        }
    }

    public static void SyncApplicationResources()
    {
        var app = System.Windows.Application.Current;
        if (app is null) return;
        var p = Current;
        app.Resources["ThemeWindowBg"] = p.WindowBgBrush;
        app.Resources["ThemeCardBg"] = p.CardBgBrush;
        app.Resources["ThemeControlBg"] = new SolidColorBrush(p.IsDark
            ? Color.FromArgb(32, 255, 255, 255)
            : Color.FromArgb(255, 255, 255, 255));
        app.Resources["ThemeHoverBg"] = p.HoverBgBrush;
        app.Resources["ThemeBorder"] = p.BorderBrush;
        app.Resources["ThemeTextPrimary"] = p.PrimaryTextBrush;
        app.Resources["ThemeTextSecondary"] = p.SecondaryTextBrush;
        app.Resources["ThemeAccent"] = p.AccentBrush;
        app.Resources["ThemePopupBg"] = new SolidColorBrush(p.IsDark
            ? Color.FromArgb(250, 34, 35, 42)
            : Color.FromArgb(252, 250, 251, 254));
    }

    public static Color ToWpfColor(RgbColor c, byte? alphaOverride = null) =>
        Color.FromArgb(alphaOverride ?? c.A, c.R, c.G, c.B);

    public static SolidColorBrush ToBrush(RgbColor c, byte? alphaOverride = null)
    {
        var b = new SolidColorBrush(ToWpfColor(c, alphaOverride));
        b.Freeze();
        return b;
    }

    public static Color ResolveColor(string? colorKey, double? utilization = null, RamPressureLevel? pressure = null, bool reverseUtil = false)
    {
        var rgb = SColorPalette.Resolve(colorKey, Current.AccentRgb, Current.ForegroundRgb, utilization, pressure, reverseUtil);
        return ToWpfColor(rgb);
    }

    public static SolidColorBrush ResolveBrush(string? colorKey, double? utilization = null, RamPressureLevel? pressure = null, bool reverseUtil = false)
    {
        var b = new SolidColorBrush(ResolveColor(colorKey, utilization, pressure, reverseUtil));
        b.Freeze();
        return b;
    }

    public static void ApplyWindowChrome(Window window)
    {
        try
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;

            int dark = Current.IsDark ? 1 : 0;
            DwmSetWindowAttribute(hwnd, 20 /* DWMWA_USE_IMMERSIVE_DARK_MODE */, ref dark, sizeof(int));

            int cornerPref = 2 /* DWMWCP_ROUND */;
            DwmSetWindowAttribute(hwnd, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, ref cornerPref, sizeof(int));
        }
        catch { }
    }

    private static ThemePalette BuildPalette(AppThemeMode mode)
    {
        var isDark = mode switch
        {
            AppThemeMode.Dark => true,
            AppThemeMode.Light => false,
            _ => IsWindowsDarkMode()
        };

        var accent = ReadWindowsAccentColor();

        return isDark
            ? new ThemePalette
            {
                IsDark = true,
                AccentColor = accent,
                WindowBg = Color.FromArgb(245, 28, 29, 34),
                SidebarBg = Color.FromArgb(255, 22, 23, 27),
                StatusBarBg = Color.FromArgb(232, 20, 21, 26),
                CardBg = Color.FromArgb(18, 255, 255, 255),
                HoverBg = Color.FromArgb(28, 255, 255, 255),
                SelectedBg = accent,
                BorderColor = Color.FromArgb(34, 255, 255, 255),
                PrimaryText = Color.FromRgb(245, 245, 247),
                SecondaryText = Color.FromRgb(161, 161, 168),
                TertiaryText = Color.FromRgb(115, 115, 122),
                TrackBg = Color.FromArgb(36, 255, 255, 255)
            }
            : new ThemePalette
            {
                IsDark = false,
                AccentColor = accent,
                WindowBg = Color.FromArgb(248, 244, 245, 248),
                SidebarBg = Color.FromArgb(255, 236, 238, 243),
                StatusBarBg = Color.FromArgb(238, 248, 249, 252),
                CardBg = Color.FromArgb(255, 255, 255, 255),
                HoverBg = Color.FromArgb(18, 0, 0, 0),
                SelectedBg = accent,
                BorderColor = Color.FromArgb(28, 0, 0, 0),
                PrimaryText = Color.FromRgb(28, 28, 32),
                SecondaryText = Color.FromRgb(102, 102, 110),
                TertiaryText = Color.FromRgb(142, 142, 150),
                TrackBg = Color.FromArgb(28, 0, 0, 0)
            };
    }

    private static bool IsWindowsDarkMode()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("AppsUseLightTheme") is int val)
                return val == 0;
        }
        catch { }
        return true;
    }

    private static Color ReadWindowsAccentColor()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM");
            if (key?.GetValue("AccentColor") is int abgr)
            {
                byte r = (byte)(abgr & 0xFF);
                byte g = (byte)((abgr >> 8) & 0xFF);
                byte b = (byte)((abgr >> 16) & 0xFF);
                return Color.FromRgb(r, g, b);
            }
        }
        catch { }
        return Color.FromRgb(10, 132, 255);
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
}
