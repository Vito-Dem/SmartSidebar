using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SmartSidebar.Core;

namespace SmartSidebar.Settings;

/// <summary>Impostazioni divise per funzione: a sinistra l'elenco, a destra solo quello che riguarda la voce scelta.</summary>
public partial class SettingsWindow : Window
{
    const string General = "generale";

    readonly Config _cfg;
    readonly List<CardSetting> _cards;
    SettingsPage? _page;
    string _id = "";

    public SettingsWindow(string id = General)
    {
        InitializeComponent();
        // copia: Annulla non deve toccare la configurazione in uso
        _cfg = JsonSerializer.Deserialize<Config>(JsonSerializer.Serialize(Config.Current))!;
        _cfg.StartWithWindows = Autostart.Enabled;
        _cards = _cfg.CardLayout();
        Select(id);
    }

    SettingsPage CreatePage(string id) => id switch
    {
        General => new GeneralPage(_cfg),
        "calendario" => new CalendarPage(_cfg),
        "dafare" => new TodoPage(_cfg),
        "meteo" => new WeatherPage(_cfg),
        "acqua" => new WaterPage(_cfg),
        "posta" => new MailPage(_cfg),
        "claude" => new ClaudePage(_cfg),
        "focus" => new FocusPage(_cfg),
        "servizi" => new ServicesPage(_cfg),
        "porte" => new PortsPage(_cfg),
        "git" => new GitPage(_cfg),
        "azioni" => new ActionsPage(_cfg),
        _ => new EmptyPage(_cfg),
    };

    /// <summary>Passa a un'altra voce; se in quella attuale c'e' un errore resta li' e lo mostra.</summary>
    public void Select(string id)
    {
        if (id == _id || !ApplyPage()) return;
        _id = id;
        var info = Config.AllCards.FirstOrDefault(c => c.Id == id);
        PageIcon.Text = info?.Glyph ?? "";
        PageIcon.Foreground = Ui.Brush(info?.Color ?? "Lilac");
        PageTitle.Text = info?.Title ?? "Generale";
        PageAbout.Text = info?.About ?? "Quello che riguarda tutta la barra.";
        CardTools.Visibility = info == null ? Visibility.Collapsed : Visibility.Visible;
        WhenBox.Visibility = Smart.Cards.ContainsKey(id) ? Visibility.Visible : Visibility.Collapsed;
        if (Smart.Cards.TryGetValue(id, out var when))
        {
            WhenNote.Text = "Solo quando serve: " + when + ".";
            When.SelectedIndex = _cards.First(c => c.Id == id).OnlyWhenUseful ? 0 : 1;
        }
        Host.Content = _page = CreatePage(id);
        Scroll.ScrollToTop();
        Refresh();
    }

    bool ApplyPage()
    {
        Error.Text = _page?.Apply() ?? "";
        return Error.Text.Length == 0;
    }

    void Refresh()
    {
        Nav.Children.Clear();
        Nav.Children.Add(NavRow(General, "Generale", "", "Lilac", true));
        Nav.Children.Add(new TextBlock { Text = "NELLA BARRA", FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = Ui.Brush("Muted"), Margin = new Thickness(8, 14, 0, 4) });
        foreach (var c in _cards)
        {
            var info = Config.AllCards.First(a => a.Id == c.Id);
            Nav.Children.Add(NavRow(c.Id, info.Title, info.Glyph, info.Color, c.Show));
        }
        var i = _cards.FindIndex(c => c.Id == _id);
        if (i < 0) return;
        Visible.IsChecked = _cards[i].Show;
        Up.IsEnabled = i > 0;
        Down.IsEnabled = i < _cards.Count - 1;
    }

    Button NavRow(string id, string title, string glyph, string color, bool shown)
    {
        var row = new DockPanel { Margin = new Thickness(4, 1, 4, 1), Opacity = shown ? 1 : 0.45 };
        row.Children.Add(new TextBlock { Text = glyph, Style = (Style)FindResource("Glyph"), Foreground = Ui.Brush(color), Width = 24, FontSize = 14 });
        if (!shown)
        {
            var hidden = new TextBlock { Text = "nascosta", FontSize = 10, Foreground = Ui.Brush("Sub"), VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(hidden, Dock.Right);
            row.Children.Add(hidden);
        }
        row.Children.Add(new TextBlock { Text = title, FontSize = 13, VerticalAlignment = VerticalAlignment.Center, FontWeight = id == _id ? FontWeights.SemiBold : FontWeights.Normal });
        var b = new Button
        {
            Style = (Style)FindResource("RowButton"), Margin = new Thickness(0),
            Content = new Border { Background = id == _id ? Ui.Brush("Field") : Brushes.Transparent, CornerRadius = new CornerRadius(7), Padding = new Thickness(2), Child = row },
        };
        System.Windows.Automation.AutomationProperties.SetName(b, title);
        b.Click += (_, _) => Select(id);
        return b;
    }

    // ---- visibilita' e ordine della card scelta

    void Visible_Click(object sender, RoutedEventArgs e)
    {
        _cards.First(c => c.Id == _id).Show = Visible.IsChecked == true;
        Refresh();
    }

    void When_Changed(object sender, SelectionChangedEventArgs e)
    {
        // scrive solo una scelta diversa: cosi' chi non tocca niente segue il valore di partenza
        if (_cards.FirstOrDefault(c => c.Id == _id) is { } card && card.OnlyWhenUseful != (When.SelectedIndex == 0)) card.Always = When.SelectedIndex == 1;
    }

    void Up_Click(object sender, RoutedEventArgs e) => Move(-1);
    void Down_Click(object sender, RoutedEventArgs e) => Move(+1);

    void Move(int delta)
    {
        int i = _cards.FindIndex(c => c.Id == _id), to = i + delta;
        if (i < 0 || to < 0 || to >= _cards.Count) return;
        (_cards[i], _cards[to]) = (_cards[to], _cards[i]);
        Refresh();
    }

    void Feedback_Click(object sender, RoutedEventArgs e) => Ui.OpenUrl($"https://github.com/{Updater.Repo}/issues");

    // ---- salvataggio

    void Cancel_Click(object sender, RoutedEventArgs e) => Close();

    void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!ApplyPage()) return;
        _cfg.Cards = _cards;
        _cfg.FirstRun = false;
        try
        {
            if (_cfg.StartWithWindows != Autostart.Enabled) Autostart.Enabled = _cfg.StartWithWindows;
            Config.Save(_cfg);
        }
        catch (Exception ex)
        {
            Store.Log("impostazioni: " + ex.Message);
            Error.Text = "Non riesco a salvare: " + ex.Message;
            return;
        }
        DialogResult = true;
    }
}
