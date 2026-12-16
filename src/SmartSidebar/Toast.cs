using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using SmartSidebar.Core;

namespace SmartSidebar;

/// <summary>
/// Piccoli avvisi accanto alla barra, impilati dal basso: spariscono da soli dopo i secondi scelti nelle impostazioni,
/// ma non mentre ci stai sopra col mouse. Quelli che non entrano nello schermo aspettano il loro turno. Un avviso con
/// la stessa chiave prende il posto del precedente.
/// </summary>
public class Toast : Window
{
    const double Gap = 10;
    static readonly List<Toast> Open = [];
    static readonly List<Toast> Waiting = [];
    static readonly HashSet<string> Expired = [];

    readonly string _key;

    Toast(string key, string title, string text, string color, (string Label, Action Act)[] buttons)
    {
        _key = key;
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
        var timer = new DispatcherTimer();
        timer.Tick += (_, _) => { Expired.Add(_key); Close(); };
        void Countdown()
        {
            // il mouse puo' "uscire" anche da un avviso appena chiuso
            if (!Open.Contains(this) || Config.Current.ToastSeconds is not (> 0 and var seconds)) return;
            timer.Interval = TimeSpan.FromSeconds(seconds);
            timer.Start();
        }
        // il tempo parte da quando si vede, non da quando si mette in coda
        Loaded += (_, _) => { if (!IsMouseOver) Countdown(); };
        MouseEnter += (_, _) => timer.Stop();
        MouseLeave += (_, _) => Countdown();
        Closed += (_, _) => { timer.Stop(); if (Open.Remove(this)) Arrange(); };
    }

    static T Res<T>(string key) => (T)Application.Current.Resources[key];

    /// <summary>Chiavi degli avvisi a schermo, in attesa o spariti da soli senza che nessuno se ne occupasse.</summary>
    public static IEnumerable<string> Keys => Open.Concat(Waiting).Select(t => t._key).Union(Expired).ToList();

    public static void Show(string key, string title, string text, string color, params (string Label, Action Act)[] buttons)
    {
        Dismiss(key);
        Waiting.Add(new Toast(key, title, text, color, buttons));
        Arrange();
    }

    /// <summary>Toglie l'avviso: la cosa e' gia' stata fatta da un'altra parte.</summary>
    public static void Dismiss(string key)
    {
        Expired.Remove(key);
        Waiting.RemoveAll(t => t._key == key);
        foreach (var t in Open.Where(t => t._key == key).ToList()) t.Close();
    }

    // in basso a sinistra, appena a destra della barra; i piu' vecchi in basso
    static void Arrange()
    {
        var bar = Application.Current.MainWindow;
        var work = SystemParameters.WorkArea;
        // niente bar.Left: mentre la barra si aggancia, Windows la sposta per un attimo e gli avvisi finirebbero lontani
        var left = Math.Max(work.Left, bar?.IsVisible == true ? bar.ActualWidth : 0) + 12;
        var bottom = work.Bottom - 12;
        foreach (var t in Open) Place(t);
        while (Waiting.Count > 0)
        {
            var t = Waiting[0];
            ((FrameworkElement)t.Content).Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            if (Open.Count > 0 && bottom - ((FrameworkElement)t.Content).DesiredSize.Height < work.Top) return;
            Waiting.RemoveAt(0);
            Open.Add(t);
            t.Left = left;
            t.Show();
            Place(t);
        }

        void Place(Toast t)
        {
            t.Left = left;
            t.Top = bottom - t.ActualHeight;
            bottom = t.Top - Gap;
        }
    }
}
