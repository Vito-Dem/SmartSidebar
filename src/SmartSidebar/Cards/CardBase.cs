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

    public CardInfo Info { get; private set; } = Config.AllCards[0];

    /// <summary>Testo piccolo a destra del titolo ("3 oggi", "salvato"...).</summary>
    protected string Extra { set => _extra.Text = value; }

    protected Brush Accent => Ui.Brush(Info.Color);

    public Border Wrap(CardInfo info)
    {
        Info = info;
        _extra.Style = (Style)Application.Current.Resources["CardExtra"];
        _extra.MaxWidth = 130;  // il titolo resta sempre leggibile
        _extra.TextTrimming = TextTrimming.CharacterEllipsis;
        var head = new DockPanel { Style = (Style)Application.Current.Resources["CardHead"] };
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
        Highlight(false);
        return _shell;
    }

    /// <summary>La barra si chiude: salvare quello che manca, rimettere a posto lo schermo.</summary>
    public virtual void Shutdown() { }

    /// <summary>Bordo colorato quando la card chiede attenzione (ora di bere, promemoria).</summary>
    protected void Highlight(bool on)
    {
        if (_shell != null) _shell.BorderBrush = on ? Accent : Brushes.Transparent;
    }
}
