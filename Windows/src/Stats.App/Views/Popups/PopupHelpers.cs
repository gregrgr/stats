using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Stats.App.Resources;
using Stats.App.Services;
using Stats.Core.Localization;
using Stats.Core.Models;
using Stats.Hardware;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;

namespace Stats.App.Views.Popups;

public static class PopupUi
{
    public static Grid CreateSectionSeparator(string title, UIElement? rightButton = null)
    {
        var pal = ThemeManager.Current;
        var grid = new Grid { Margin = new Thickness(0, 10, 0, 6) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        if (rightButton is not null)
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var leftLine = new Border { Height = 1, Background = pal.BorderBrush, VerticalAlignment = VerticalAlignment.Center };
        var lbl = new TextBlock
        {
            Text = title,
            FontFamily = VectorIcons.UiFont,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = pal.SecondaryTextBrush,
            Margin = new Thickness(10, 0, 10, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        var rightLine = new Border { Height = 1, Background = pal.BorderBrush, VerticalAlignment = VerticalAlignment.Center };

        Grid.SetColumn(leftLine, 0);
        Grid.SetColumn(lbl, 1);
        Grid.SetColumn(rightLine, 2);
        grid.Children.Add(leftLine);
        grid.Children.Add(lbl);
        grid.Children.Add(rightLine);

        if (rightButton is not null)
        {
            Grid.SetColumn(rightButton, 3);
            grid.Children.Add(rightButton);
        }

        return grid;
    }

    public static (Grid Row, TextBlock ValueText) CreateDetailRow(string label, string initialValue = "n/a", Color? dotColor = null, bool copyable = false)
    {
        var pal = ThemeManager.Current;
        var grid = new Grid { Margin = new Thickness(2, 3, 2, 3) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var left = new Grid { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
        if (dotColor.HasValue)
        {
            left.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            left.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var dotBrush = new SolidColorBrush(dotColor.Value); dotBrush.Freeze();
            var dot = new Border
            {
                Width = 9,
                Height = 9,
                CornerRadius = new CornerRadius(4.5),
                Background = dotBrush,
                Margin = new Thickness(0, 0, 7, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(dot, 0);
            left.Children.Add(dot);

            var lbl = new TextBlock
            {
                Text = label,
                FontFamily = VectorIcons.UiFont,
                FontSize = 13,
                Foreground = pal.SecondaryTextBrush,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(lbl, 1);
            left.Children.Add(lbl);
        }
        else
        {
            left.Children.Add(new TextBlock
            {
                Text = label,
                FontFamily = VectorIcons.UiFont,
                FontSize = 13,
                Foreground = pal.SecondaryTextBrush,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            });
        }

        var val = new TextBlock
        {
            Text = initialValue,
            FontFamily = VectorIcons.UiFont,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = pal.PrimaryTextBrush,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };

        if (copyable)
        {
            val.Cursor = Cursors.Hand;
            val.ToolTip = Localizer.T("Click to copy");
            val.MouseLeftButtonUp += (_, _) =>
            {
                try
                {
                    if (!string.IsNullOrWhiteSpace(val.Text) && val.Text != "n/a")
                        Clipboard.SetText(val.Text);
                }
                catch { }
            };
        }

        Grid.SetColumn(left, 0);
        Grid.SetColumn(val, 1);
        grid.Children.Add(left);
        grid.Children.Add(val);
        return (grid, val);
    }

    public static (StackPanel Container, TextBlock ValueText) CreateDashboardMetric(IconKind icon, string label, string value = "n/a", Color? iconColor = null)
    {
        var pal = ThemeManager.Current;
        var sp = new StackPanel { Margin = new Thickness(0, 3, 0, 4) };
        var top = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        var iconBrush = iconColor.HasValue ? new SolidColorBrush(iconColor.Value) : pal.SecondaryTextBrush;
        var vec = VectorIcons.Create(icon, 13.5, iconBrush, 1.85);
        if (vec is FrameworkElement fe)
        {
            fe.Margin = new Thickness(0, 0, 6, 0);
            fe.VerticalAlignment = VerticalAlignment.Center;
        }
        top.Children.Add(vec);
        top.Children.Add(new TextBlock
        {
            Text = label,
            FontFamily = VectorIcons.UiFont,
            FontSize = 11.5,
            Foreground = pal.SecondaryTextBrush,
            VerticalAlignment = VerticalAlignment.Center
        });

        var val = new TextBlock
        {
            Text = value,
            FontFamily = VectorIcons.DisplayFont,
            FontSize = 14.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = pal.PrimaryTextBrush,
            Margin = new Thickness(19, 1, 0, 0)
        };
        sp.Children.Add(top);
        sp.Children.Add(val);
        return (sp, val);
    }

    public static Button CreateMiniIconButton(IconKind icon, string tooltip, Action onClick)
    {
        var pal = ThemeManager.Current;
        var btn = new Button
        {
            Content = VectorIcons.Create(icon, 13.5, pal.SecondaryTextBrush, 1.85),
            ToolTip = tooltip,
            Width = 24,
            Height = 24,
            Margin = new Thickness(4, 0, 0, 0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        btn.Click += (_, _) => onClick();
        return btn;
    }
}

public sealed class TopProcessesSection : StackPanel
{
    private readonly StackPanel _rowsPanel = new();
    private int? _lockedPid;
    private IReadOnlyList<TopProcess> _lastList = [];

    public TopProcessesSection()
    {
        Children.Add(PopupUi.CreateSectionSeparator(Localizer.T("Top processes")));
        Children.Add(_rowsPanel);
    }

    public void Update(IReadOnlyList<TopProcess> processes)
    {
        _lastList = processes;
        Render();
    }

    private void Render()
    {
        var pal = ThemeManager.Current;
        _rowsPanel.Children.Clear();

        if (_lastList.Count == 0)
        {
            _rowsPanel.Children.Add(new TextBlock
            {
                Text = "—",
                FontFamily = VectorIcons.UiFont,
                FontSize = 12.5,
                Foreground = pal.TertiaryTextBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 6, 0, 6)
            });
            return;
        }

        foreach (var proc in _lastList)
        {
            var isLocked = _lockedPid == proc.Pid;
            var rowBorder = new Border
            {
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(6, 4, 6, 4),
                Background = isLocked ? pal.HoverBgBrush : Brushes.Transparent,
                Cursor = Cursors.Hand,
                ToolTip = $"PID: {proc.Pid} · {Localizer.T("Click row to lock/kill")}"
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            if (isLocked)
            {
                var killBtn = new Button
                {
                    Content = VectorIcons.Create(IconKind.Close, 10, Brushes.White, 2.4),
                    Width = 18,
                    Height = 18,
                    Padding = new Thickness(0),
                    Background = new SolidColorBrush(Color.FromRgb(255, 69, 58)),
                    BorderThickness = new Thickness(0),
                    Cursor = Cursors.Hand,
                    ToolTip = $"Kill {proc.Name} (PID {proc.Pid})"
                };
                killBtn.Click += (_, e) =>
                {
                    e.Handled = true;
                    CpuReader.TryKillProcess(proc.Pid);
                    _lockedPid = null;
                };
                Grid.SetColumn(killBtn, 0);
                grid.Children.Add(killBtn);
            }
            else
            {
                var dot = new Border
                {
                    Width = 6,
                    Height = 6,
                    CornerRadius = new CornerRadius(3),
                    Background = pal.AccentBrush,
                    Opacity = 0.75,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(3, 0, 0, 0)
                };
                Grid.SetColumn(dot, 0);
                grid.Children.Add(dot);
            }

            var nameText = new TextBlock
            {
                Text = proc.Name,
                FontFamily = VectorIcons.UiFont,
                FontSize = 13,
                Foreground = pal.PrimaryTextBrush,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(2, 0, 10, 0)
            };
            var valText = new TextBlock
            {
                Text = proc.FormattedValue,
                FontFamily = VectorIcons.UiFont,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = pal.PrimaryTextBrush,
                VerticalAlignment = VerticalAlignment.Center
            };

            Grid.SetColumn(nameText, 1);
            Grid.SetColumn(valText, 2);
            grid.Children.Add(nameText);
            grid.Children.Add(valText);

            rowBorder.Child = grid;
            rowBorder.MouseEnter += (_, _) => { if (!isLocked) rowBorder.Background = pal.CardBgBrush; };
            rowBorder.MouseLeave += (_, _) => { if (!isLocked) rowBorder.Background = Brushes.Transparent; };
            rowBorder.MouseLeftButtonUp += (_, _) =>
            {
                _lockedPid = _lockedPid == proc.Pid ? null : proc.Pid;
                Render();
            };

            _rowsPanel.Children.Add(rowBorder);
        }
    }
}
