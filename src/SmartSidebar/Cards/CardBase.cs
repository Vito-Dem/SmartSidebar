using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SmartSidebar.Core;

namespace SmartSidebar.Cards;

/// <summary>Base di ogni card: la cornice arrotondata con icona, titolo e testo a destra (Extra).</summary>
public class CardBase : UserControl
{
    readonly TextBlock _extra = new();
    Border? _shell;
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
        _shell = new Border { Style = (Style)Application.Current.Resources["Card"], Child = body, BorderThickness = new Thickness(1.5) };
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
}
