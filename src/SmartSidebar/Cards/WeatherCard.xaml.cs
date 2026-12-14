using System.Windows;
using System.Windows.Controls;
using SmartSidebar.Core;

namespace SmartSidebar.Cards;

/// <summary>Meteo attuale e della giornata da Open-Meteo, aggiornato ogni 15 minuti.</summary>
public partial class WeatherCard : CardBase
{
    public WeatherCard()
    {
        InitializeComponent();
        Now.Visibility = Chips.Visibility = Visibility.Collapsed;
        if (Config.Current.Weather != null) Empty.Text = "Carico il meteo… (serve la connessione)";
        Poller.Every(this, TimeSpan.FromMinutes(15), () => Weather.Fetch(Config.Current.Weather), Render);
    }

    void Render(WeatherNow? w)
    {
        var has = w != null;
        Useful = has;
        Now.Visibility = Chips.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
        Empty.Visibility = has ? Visibility.Collapsed : Visibility.Visible;
        if (w == null) { Extra = ""; return; }
        Extra = w.City;
        Icon.Text = Weather.Glyph(w.Code, w.IsDay);
        Icon.Foreground = Ui.Brush(w.IsDay && w.Code <= 2 ? "Butter" : "Sky");
        Temp.Text = $"{w.Temp:0}°";
        Desc.Text = $"{Weather.Describe(w.Code)} · alba {w.Sunrise:HH:mm} · tramonto {w.Sunset:HH:mm}";
        Chips.Children.Clear();
        foreach (var (text, color) in new[] { ($"{w.Min:0}° / {w.Max:0}°", "Peach"), ($"pioggia {w.Rain}%", "Sky"), ($"vento {w.Wind:0} km/h", "Mint") })
            Chips.Children.Add(new Border { Style = (Style)FindResource("Pill"), Background = Ui.Brush(color), Child = new TextBlock { Text = text } });
    }
}
