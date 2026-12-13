using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SmartSidebar.Core;

namespace SmartSidebar;

/// <summary>Personalizza: nome, card (quali e in che ordine), meteo, acqua, cartelle di sviluppo.</summary>
public partial class SettingsWindow : Window
{
    readonly Config _cfg;
    readonly List<CardSetting> _cards;

    public SettingsWindow()
    {
        InitializeComponent();
        // copia: Annulla non deve toccare la configurazione in uso
        _cfg = JsonSerializer.Deserialize<Config>(JsonSerializer.Serialize(Config.Current))!;
        _cards = _cfg.CardLayout();
        UserName.Text = _cfg.UserName;
        var w = _cfg.Water;
        Liters.Text = w.Liters.ToString(CultureInfo.CurrentCulture);
        SipMl.Text = w.SipMl.ToString();
        EveryMin.Text = w.EveryMin.ToString();
        From.Text = w.From;
        To.Text = w.To;
        ProjectsRoot.Text = _cfg.ProjectsRoot;
        VsCode.Text = _cfg.VsCode;
        ShowCity();
        RenderCards();
    }

    void ShowCity() => CityChosen.Text = _cfg.Weather is { } p ? $"Città: {p.City}" : "Nessuna città scelta";

    void RenderCards()
    {
        CardList.Children.Clear();
        for (var i = 0; i < _cards.Count; i++)
        {
            var c = _cards[i];
            var info = Config.AllCards.First(a => a.Id == c.Id);
            var row = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
            var down = Arrow("", i, +1);
            var up = Arrow("", i, -1);
            DockPanel.SetDock(down, Dock.Right);
            DockPanel.SetDock(up, Dock.Right);
            row.Children.Add(down);
            row.Children.Add(up);
            var check = new CheckBox
            {
                IsChecked = c.Show, Foreground = Ui.Brush("Text"), VerticalAlignment = VerticalAlignment.Center,
                Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Children =
                    {
                        new TextBlock { Text = info.Glyph, FontFamily = (System.Windows.Media.FontFamily)FindResource("Icons"), Foreground = Ui.Brush(info.Color), Margin = new Thickness(2, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center },
                        new TextBlock { Text = info.Title },
                    },
                },
            };
            check.Click += (_, _) => c.Show = check.IsChecked == true;
            row.Children.Add(check);
            CardList.Children.Add(row);
        }
    }

    Button Arrow(string glyph, int index, int delta)
    {
        var b = new Button { Style = (Style)FindResource("Round"), Content = glyph, Width = 24, Height = 24, FontSize = 9, Margin = new Thickness(4, 0, 0, 0) };
        var target = index + delta;
        b.IsEnabled = target >= 0 && target < _cards.Count;
        b.Click += (_, _) =>
        {
            (_cards[index], _cards[target]) = (_cards[target], _cards[index]);
            RenderCards();
        };
        return b;
    }

    // ---- meteo

    void City_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) Search_Click(sender, e);
    }

    async void Search_Click(object sender, RoutedEventArgs e)
    {
        var name = City.Text.Trim();
        if (name.Length < 2) return;
        CityResults.Children.Clear();
        CityResults.Children.Add(new TextBlock { Text = "Cerco…", Foreground = Ui.Brush("Sub") });
        List<Place> found;
        try { found = await Weather.Search(name); }
        catch (Exception ex)
        {
            CityResults.Children.Clear();
            CityResults.Children.Add(new TextBlock { Text = "Ricerca non riuscita: serve la connessione.", Foreground = Ui.Brush("Coral") });
            Store.Log("ricerca città: " + ex.Message);
            return;
        }
        CityResults.Children.Clear();
        if (found.Count == 0) CityResults.Children.Add(new TextBlock { Text = "Nessuna città trovata.", Foreground = Ui.Brush("Sub") });
        foreach (var p in found)
        {
            var b = new Button
            {
                Style = (Style)FindResource("RowButton"),
                Content = new TextBlock { Text = $"{p.Name}  ·  {p.Detail}", Foreground = Ui.Brush("Text") },
            };
            b.Click += (_, _) =>
            {
                _cfg.Weather = new WeatherPlace { City = p.Name, Latitude = p.Latitude, Longitude = p.Longitude };
                CityResults.Children.Clear();
                City.Clear();
                ShowCity();
            };
            CityResults.Children.Add(b);
        }
    }

    // ---- salvataggio

    void OpenData_Click(object sender, RoutedEventArgs e) => Ui.Open(Store.Dir, "folder");

    void Cancel_Click(object sender, RoutedEventArgs e) => Close();

    void Save_Click(object sender, RoutedEventArgs e)
    {
        var ok = double.TryParse(Liters.Text.Replace('.', ','), NumberStyles.Float, CultureInfo.GetCultureInfo("it-IT"), out var liters)
                 & int.TryParse(SipMl.Text, out var sip) & int.TryParse(EveryMin.Text, out var every)
                 & TimeSpan.TryParseExact(From.Text, @"h\:mm", null, out _) & TimeSpan.TryParseExact(To.Text, @"h\:mm", null, out _);
        if (!ok || liters is < 0.25 or > 6 || sip is < 10 or > 1000 || every is < 5 or > 240)
        {
            Error.Text = "Acqua: litri da 0,25 a 6, sorso da 10 a 1000 ml, promemoria da 5 a 240 minuti, orari come 08:30.";
            return;
        }
        _cfg.UserName = UserName.Text.Trim();
        _cfg.Water = new WaterSettings { Liters = liters, SipMl = sip, EveryMin = every, From = From.Text.Trim(), To = To.Text.Trim() };
        _cfg.ProjectsRoot = ProjectsRoot.Text.Trim();
        _cfg.VsCode = VsCode.Text.Trim();
        _cfg.Cards = _cards;
        _cfg.FirstRun = false;
        Config.Save(_cfg);
        DialogResult = true;
    }
}
