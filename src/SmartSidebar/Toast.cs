using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SmartSidebar.Core;

namespace SmartSidebar;

/// <summary>Piccolo avviso accanto alla barra, in basso, con fino a due pulsanti. Uno alla volta.</summary>
public class Toast : Window
{
    static Toast? _current;

    Toast(string title, string text, string color, (string Label, Action Act)[] buttons)
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        ShowActivated = false;
        SizeToContent = SizeToContent.WidthAndHeight;
        FontFamily = (FontFamily)Application.Current.Resources["UiFont"];

        var accent = Ui.Brush(color);
        var body = new StackPanel { Width = 260 };
        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        var close = new Button { Style = Res<Style>("Round"), Content = "", Width = 22, Height = 22, FontSize = 9, Margin = new Thickness(0) };
        close.Click += (_, _) => Close();
        DockPanel.SetDock(close, Dock.Right);
        head.Children.Add(close);
        head.Children.Add(new TextBlock { Text = title, Foreground = accent, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        body.Children.Add(head);
        body.Children.Add(new TextBlock { Text = text, Foreground = Ui.Brush("Text"), FontSize = 14, TextWrapping = TextWrapping.Wrap });
        if (buttons.Length > 0)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
            for (var i = 0; i < buttons.Length; i++)
            {
                var (label, act) = buttons[i];
                var b = new Button { Style = Res<Style>("Chip"), Content = label, Background = i == 0 ? accent : Ui.Brush("Field") };
                if (i > 0) b.Foreground = Ui.Brush("Text");
                b.Click += (_, _) => { Close(); act(); };
                row.Children.Add(b);
            }
            body.Children.Add(row);
        }
        Content = new Border
        {
            Background = Ui.Brush("CardBg"), BorderBrush = accent, BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(16), Padding = new Thickness(14, 10, 10, 12), Child = body,
        };
    }

    static T Res<T>(string key) => (T)Application.Current.Resources[key];

    public static void Show(string title, string text, string color, params (string Label, Action Act)[] buttons)
    {
        _current?.Close();
        var t = new Toast(title, text, color, buttons);
        t.Closed += (_, _) => { if (_current == t) _current = null; };
        _current = t;
        t.Show();
        // in basso a sinistra, appena a destra della barra
        var bar = Application.Current.MainWindow;
        var work = SystemParameters.WorkArea;
        t.Left = (bar?.IsVisible == true ? bar.Left + bar.ActualWidth : work.Left) + 12;
        t.Top = work.Bottom - t.ActualHeight - 12;
    }
}
