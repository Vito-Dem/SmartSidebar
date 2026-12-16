using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using SmartSidebar.Core;

namespace SmartSidebar.Cards;

/// <summary>Base di ogni card: la cornice arrotondata con icona, titolo e testo a destra (Extra).</summary>
public class CardBase : UserControl
{
    readonly TextBlock _extra = new();
    Border? _shell;
    Grid? _attention;
    bool _smart, _useful;

    /// <summary>"Mostra tutte le card": per un momento si vedono anche quelle senza niente da dire.</summary>
    public static bool ShowAll { get; set; }

    /// <summary>C'e' qualcosa che adesso serve? Se no la card sparisce, a meno che si sia scelto di vederla sempre.</summary>
    protected bool Useful { set { _useful = value; UpdateVisibility(); } }

    protected bool ShowsEverything => !_smart || ShowAll;

    public void UpdateVisibility()
    {
        if (_shell == null) return;
        if (ShowsEverything || _useful) _shell.Visibility = Visibility.Visible;
        else if (!_shell.IsMouseOver) _shell.Visibility = Visibility.Collapsed;  // non sotto il mouse: si aspetta che esca
    }

    public CardInfo Info { get; private set; } = Config.AllCards[0];

    /// <summary>Testo piccolo a destra del titolo ("3 oggi", "salvato"...).</summary>
    protected string Extra { set => _extra.Text = value; }

    protected Brush Accent => Ui.Brush(Info.Color);

    public Border Wrap(CardInfo info, bool onlyWhenUseful = false)
    {
        Info = info;
        _smart = onlyWhenUseful;
        _extra.Style = (Style)Application.Current.Resources["CardExtra"];
        _extra.MaxWidth = 130;  // il titolo resta sempre leggibile
        _extra.TextTrimming = TextTrimming.CharacterEllipsis;
        var head = new DockPanel { Style = (Style)Application.Current.Resources["CardHead"] };
        var gear = new Button
        {
            Content = "\uE713", Style = (Style)Application.Current.Resources["Round"], Width = 20, Height = 20, FontSize = 10,
            Margin = new Thickness(6, -3, -4, -3), Visibility = Visibility.Collapsed, ToolTip = $"Impostazioni: {info.Title}",
        };
        gear.Click += (_, _) => OpenSettings();
        DockPanel.SetDock(gear, Dock.Right);
        head.Children.Add(gear);
        head.Children.Add(new TextBlock
        {
            Text = info.Glyph, Foreground = Accent, Style = (Style)Application.Current.Resources["CardIcon"],
        });
        head.Children.Add(_extra);
        head.Children.Add(new TextBlock { Text = info.Title, Style = (Style)Application.Current.Resources["CardTitle"] });
        var body = new DockPanel();
        DockPanel.SetDock(head, Dock.Top);
        body.Children.Add(head);
        body.Children.Add(this);
        var root = new Grid();  // sopra al contenuto ci va l'animazione di Attention
        root.Children.Add(body);
        _shell = new Border { Style = (Style)Application.Current.Resources["Card"], Child = root, BorderThickness = new Thickness(1.5) };
        _shell.MouseEnter += (_, _) => gear.Visibility = Visibility.Visible;
        _shell.MouseLeave += (_, _) => { gear.Visibility = Visibility.Collapsed; UpdateVisibility(); };
        Highlight(false);
        UpdateVisibility();
        return _shell;
    }

    /// <summary>Apre le impostazioni direttamente sulla voce di questa card.</summary>
    protected void OpenSettings() => (Application.Current.MainWindow as MainWindow)?.OpenSettings(Info.Id);

    /// <summary>La barra si chiude: salvare quello che manca, rimettere a posto lo schermo.</summary>
    public virtual void Shutdown() { }

    /// <summary>Bordo colorato quando la card chiede attenzione (ora di bere, promemoria).</summary>
    protected void Highlight(bool on)
    {
        if (_shell != null) _shell.BorderBrush = on ? Accent : Brushes.Transparent;
    }

    /// <summary>La card si anima finche' non ci si occupa di lei: bordo che gira, bagliore che pulsa e una luce che scende.</summary>
    protected void Attention(bool on)
    {
        if (_shell == null || on == (_attention != null)) return;
        var root = (Panel)_shell.Child;
        if (!on) { root.Children.Remove(_attention); _attention = null; return; }

        static Color Of(string key) => ((SolidColorBrush)Ui.Brush(key)).Color;
        var spin = new RotateTransform(0, 0.5, 0.5);
        var fall = new TranslateTransform(0, -1);
        var frame = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0), EndPoint = new Point(1, 1), RelativeTransform = spin,
            GradientStops = new(new[] { "Peach", "Rose", "Lilac", "Sky", "Peach" }.Select((c, i) => new GradientStop(Of(c), i / 4.0))),
        };
        var light = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0), EndPoint = new Point(0, 1), RelativeTransform = fall,
            GradientStops = [new(Colors.Transparent, 0), new(Color.FromArgb(0x55, 0xFF, 0xB4, 0x8A), 0.9), new(Color.FromArgb(0xAA, 0xFF, 0xFF, 0xFF), 0.98), new(Colors.Transparent, 1)],
        };
        Border Layer(Brush? back) => new() { CornerRadius = _shell.CornerRadius, Background = back };
        Border glow = Layer(Ui.Brush(Info.Color)), beam = Layer(light), edge = Layer(null);
        glow.Opacity = 0;
        edge.BorderBrush = frame;
        edge.BorderThickness = new Thickness(3);
        // copre anche il margine interno della card, fino al bordo; non prende i clic
        Thickness p = _shell.Padding, b = _shell.BorderThickness;
        _attention = new Grid { IsHitTestVisible = false, Margin = new Thickness(-p.Left - b.Left, -p.Top - b.Top, -p.Right - b.Right, -p.Bottom - b.Bottom) };
        foreach (var layer in new[] { glow, beam, edge }) _attention.Children.Add(layer);
        root.Children.Add(_attention);
        if (!SystemParameters.ClientAreaAnimation) return;  // animazioni di Windows spente: resta il bordo colorato, fermo

        static void Run(IAnimatable target, DependencyProperty property, double from, double to, double seconds, bool back = false)
        {
            var a = new DoubleAnimation(from, to, TimeSpan.FromSeconds(seconds)) { RepeatBehavior = RepeatBehavior.Forever, AutoReverse = back };
            if (back) a.EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut };
            Timeline.SetDesiredFrameRate(a, 30);
            target.BeginAnimation(property, a);
        }
        Run(spin, RotateTransform.AngleProperty, 0, 360, 2);
        Run(glow, OpacityProperty, 0, 0.2, 0.7, back: true);
        Run(fall, TranslateTransform.YProperty, -1, 1, 1.8);
    }
}
