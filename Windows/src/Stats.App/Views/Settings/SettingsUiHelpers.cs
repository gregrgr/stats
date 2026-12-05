using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Stats.App.Resources;
using Stats.App.Services;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;

namespace Stats.App.Views.Settings;

public static class SettingsUi
{
    public static Border CreateSection(string? title, params UIElement[] rows)
    {
        var pal = ThemeManager.Current;
        var outer = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };

        if (!string.IsNullOrWhiteSpace(title))
        {
            outer.Children.Add(new TextBlock
            {
                Text = title,
                FontFamily = VectorIcons.UiFont,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = pal.SecondaryTextBrush,
                Margin = new Thickness(4, 0, 0, 8)
            });
        }

        var card = new Border
        {
            Background = pal.CardBgBrush,
            BorderBrush = pal.BorderBrush,
            BorderThickness = new Thickness(0.9),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(15, 6, 15, 6)
        };

        var stack = new StackPanel();
        for (var i = 0; i < rows.Length; i++)
        {
            if (i > 0)
            {
                stack.Children.Add(new Border
                {
                    Height = 1,
                    Background = pal.BorderBrush,
                    Margin = new Thickness(0, 3, 0, 3)
                });
            }
            stack.Children.Add(rows[i]);
        }

        card.Child = stack;
        outer.Children.Add(card);
        return new Border { Child = outer };
    }

    public static Grid CreateRow(string label, UIElement control, string? subtitle = null)
    {
        var pal = ThemeManager.Current;
        var grid = new Grid { MinHeight = 44, Margin = new Thickness(0, 3, 0, 3) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
        left.Children.Add(new TextBlock
        {
            Text = label,
            FontFamily = VectorIcons.UiFont,
            FontSize = 14,
            Foreground = pal.PrimaryTextBrush,
            TextWrapping = TextWrapping.Wrap
        });
        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            left.Children.Add(new TextBlock
            {
                Text = subtitle,
                FontFamily = VectorIcons.UiFont,
                FontSize = 12,
                Foreground = pal.SecondaryTextBrush,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 0)
            });
        }

        if (control is FrameworkElement fe)
            fe.VerticalAlignment = VerticalAlignment.Center;

        Grid.SetColumn(left, 0);
        Grid.SetColumn(control, 1);
        grid.Children.Add(left);
        grid.Children.Add(control);
        return grid;
    }

    public static Grid CreateInfoRow(string label, string value)
    {
        var pal = ThemeManager.Current;
        var tb = new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(value) ? "—" : value,
            FontFamily = VectorIcons.UiFont,
            FontSize = 13.5,
            LineHeight = 20,
            Foreground = pal.SecondaryTextBrush,
            TextAlignment = TextAlignment.Right,
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 370
        };
        return CreateRow(label, tb);
    }

    public static CheckBox CreateToggle(bool isChecked, Action<bool> onChanged)
    {
        var cb = new CheckBox
        {
            IsChecked = isChecked,
            Cursor = Cursors.Hand,
            VerticalAlignment = VerticalAlignment.Center,
            Style = CreateSwitchStyle()
        };
        cb.Checked += (_, _) => onChanged(true);
        cb.Unchecked += (_, _) => onChanged(false);
        return cb;
    }

    public static ComboBox CreateCombo<T>(IEnumerable<(T Value, string Label)> items, T selected, Action<T> onChanged, double width = 192)
    {
        var list = items.ToList();
        var combo = new ComboBox
        {
            Width = width,
            Height = 32,
            FontFamily = VectorIcons.UiFont,
            FontSize = 13.5,
            VerticalContentAlignment = VerticalAlignment.Center,
            Cursor = Cursors.Hand
        };

        int selectedIdx = 0;
        for (var i = 0; i < list.Count; i++)
        {
            combo.Items.Add(new ComboBoxItem { Content = list[i].Label, Tag = list[i].Value, FontSize = 13.5 });
            if (EqualityComparer<T>.Default.Equals(list[i].Value, selected))
                selectedIdx = i;
        }
        combo.SelectedIndex = selectedIdx;
        combo.SelectionChanged += (_, _) =>
        {
            if (combo.SelectedItem is ComboBoxItem { Tag: T val })
                onChanged(val);
        };
        return combo;
    }

    public static Button CreateActionButton(string text, Action onClick, bool accent = false)
    {
        var pal = ThemeManager.Current;
        var btn = new Button
        {
            Content = text,
            FontFamily = VectorIcons.UiFont,
            Padding = new Thickness(14, 6, 14, 6),
            FontSize = 13.5,
            FontWeight = accent ? FontWeights.SemiBold : FontWeights.Medium,
            Foreground = accent ? Brushes.White : pal.PrimaryTextBrush,
            Background = accent ? pal.AccentBrush : pal.HoverBgBrush,
            BorderBrush = accent ? pal.AccentBrush : pal.BorderBrush,
            BorderThickness = new Thickness(0.9),
            Cursor = Cursors.Hand
        };
        var tpl = new ControlTemplate(typeof(Button));
        var bd = new FrameworkElementFactory(typeof(Border), "Bd");
        bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        bd.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        bd.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
        bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        bd.AppendChild(cp);
        tpl.VisualTree = bd;
        btn.Template = tpl;
        btn.Click += (_, _) => onClick();
        return btn;
    }

    public static Style CreateSwitchStyle()
    {
        var style = new Style(typeof(CheckBox));
        var template = new ControlTemplate(typeof(CheckBox));

        var borderFactory = new FrameworkElementFactory(typeof(Border), "Track");
        borderFactory.SetValue(Border.WidthProperty, 44.0);
        borderFactory.SetValue(Border.HeightProperty, 24.0);
        borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(12));
        borderFactory.SetValue(Border.BackgroundProperty, new SolidColorBrush(Color.FromArgb(85, 142, 142, 150)));
        borderFactory.SetValue(Border.PaddingProperty, new Thickness(2.5));

        var thumbFactory = new FrameworkElementFactory(typeof(Border), "Thumb");
        thumbFactory.SetValue(Border.WidthProperty, 19.0);
        thumbFactory.SetValue(Border.HeightProperty, 19.0);
        thumbFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(9.5));
        thumbFactory.SetValue(Border.BackgroundProperty, Brushes.White);
        thumbFactory.SetValue(Border.HorizontalAlignmentProperty, HorizontalAlignment.Left);

        borderFactory.AppendChild(thumbFactory);
        template.VisualTree = borderFactory;

        var checkedTrigger = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
        checkedTrigger.Setters.Add(new Setter(Border.BackgroundProperty, ThemeManager.Current.AccentBrush, "Track"));
        checkedTrigger.Setters.Add(new Setter(Border.HorizontalAlignmentProperty, HorizontalAlignment.Right, "Thumb"));
        template.Triggers.Add(checkedTrigger);

        style.Setters.Add(new Setter(Control.TemplateProperty, template));
        return style;
    }
}
