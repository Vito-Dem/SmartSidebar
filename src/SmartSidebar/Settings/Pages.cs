using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Net.Http;
using System.Windows.Input;
using Microsoft.Win32;
using SmartSidebar.Core;

namespace SmartSidebar.Settings;

public class EmptyPage : SettingsPage
{
    public EmptyPage(Config cfg) : base(cfg) => Add(Note("Qui non c'è altro da impostare: puoi solo mostrarla, nasconderla e spostarla."));
}

public class GeneralPage : SettingsPage
{
    readonly TextBox _name, _toast;
    readonly CheckBox _auto, _updates;
    readonly HotkeyBox _toggle, _palette;
    readonly List<Screen> _screens = Screens.All();
    readonly ComboBox _screen, _side;
    readonly TextBlock _updateStatus = new() { Foreground = Ui.Brush("Sub"), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };

    public GeneralPage(Config cfg) : base(cfg)
    {
        _name = Input(cfg.UserName);
        _toast = Input(cfg.ToastSeconds.ToString());
        _auto = Check("Avvia SmartSidebar insieme a Windows", cfg.StartWithWindows);
        _updates = Check("Avvisami quando c'è una nuova versione", cfg.CheckUpdates);
        _toggle = new HotkeyBox(Hotkey.Parse(cfg.ToggleKey));
        _palette = new HotkeyBox(Hotkey.Parse(cfg.PaletteKey));
        var primary = Screens.Pick(_screens, "");
        _screen = Combo(_screens.Select(s => Screens.Label(s, primary)), _screens.IndexOf(Screens.Pick(_screens, cfg.Screen)));
        _side = Combo(["A sinistra", "A destra"], cfg.RightSide ? 1 : 0);
        Add(Label("Come ti chiami? (per il saluto)"), _name, _auto,
            // con uno schermo solo non c'e' niente da scegliere
            _screens.Count > 1 ? Columns([1, 1], Field("Su quale schermo", _screen), Field("Su quale bordo", _side)) : Field("Su quale bordo", _side),
            Field("Gli avvisi spariscono dopo (secondi)", _toast),
            Note("Con 0 restano finché non li chiudi. Se ci passi sopra col mouse aspettano."),
            Columns([1, 1], Field("Scorciatoia: mostra o nascondi la barra", _toggle), Field("Scorciatoia: comandi veloci", _palette)),
            Note("Clicca sul campo e premi la nuova combinazione, con Ctrl, Alt o Win (oppure un tasto F1-F24). Canc la toglie."),
            _updates,
            Note($"Questa è la versione {Updater.Current}. Quando ne esce una nuova compare un pallino verde in alto nella barra: " +
                 "cliccalo per aggiornare. Senza il tuo clic non si installa niente."),
            UpdateRow(),
            Label("I tuoi dati stanno in " + Store.Dir),
            Chip("Apri la cartella dei dati", "Field", () => Ui.Open(Store.Dir, "folder")));
    }

    FrameworkElement UpdateRow()
    {
        Button search = null!;
        search = Chip("Cerca aggiornamenti", "Field", () => SearchUpdates(search));
        search.Margin = new Thickness(0, 0, 10, 0);
        _updateStatus.Margin = new Thickness(0);
        var row = Columns([0, 1], search, _updateStatus);
        row.Margin = new Thickness(0, 10, 0, 0);
        return row;
    }

    async void SearchUpdates(Button search)
    {
        search.IsEnabled = false;
        Status("Cerco…", "Sub");
        try
        {
            if (await Updater.Check() is not { } r) Status($"Hai già l'ultima versione ({Updater.Current}).", "Mint");
            else if (!Updater.CanUpdate) Status($"C'è la versione {r.Version}. Questa è una copia di sviluppo: si aggiorna con installa.ps1.", "Peach");
            else
            {
                (Application.Current.MainWindow as MainWindow)?.Found(r);
                Status($"C'è la versione {r.Version}: chiudi le impostazioni e clicca il pallino verde in alto nella barra.", "Peach");
            }
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            Status("Non riesco a collegarmi a GitHub: serve la connessione.", "Coral");
        }
        catch (Exception e)
        {
            Store.Log("cerca aggiornamenti: " + e.Message);
            Status("Controllo non riuscito: " + e.Message, "Coral");
        }
        finally { search.IsEnabled = true; }
    }

    void Status(string text, string color)
    {
        _updateStatus.Text = text;
        _updateStatus.Foreground = Ui.Brush(color);
    }

    public override string? Apply()
    {
        if (_toggle.Value != null && _toggle.Value == _palette.Value) return "Le due scorciatoie devono essere diverse.";
        foreach (var h in new[] { _toggle.Value, _palette.Value })
            // quelle gia' in uso dalla barra non si ricontrollano
            if (h != null && h.ToString() != Config.Current.ToggleKey && h.ToString() != Config.Current.PaletteKey && !h.IsFree())
                return $"{h} è già usata da Windows o da un altro programma: scegline un'altra.";
        if (!Number(_toast, 0, 600, out var seconds)) return "Avvisi: da 0 a 600 secondi.";
        Cfg.ToastSeconds = seconds;
        Cfg.ToggleKey = _toggle.Value?.ToString() ?? "";
        Cfg.PaletteKey = _palette.Value?.ToString() ?? "";
        Cfg.UserName = _name.Text.Trim();
        Cfg.StartWithWindows = _auto.IsChecked == true;
        Cfg.CheckUpdates = _updates.IsChecked == true;
        Cfg.RightSide = _side.SelectedIndex == 1;
        // il principale resta "vuoto": cosi' segue Windows se si cambia quale e' il principale
        if (_screens.Count > 1 && _screen.SelectedIndex >= 0)
            Cfg.Screen = _screens[_screen.SelectedIndex] is { Primary: false } s ? s.Device : "";
        return null;
    }
}

public class CalendarPage : SettingsPage
{
    readonly ComboBox _view;

    public CalendarPage(Config cfg) : base(cfg)
    {
        _view = Combo(["Mese intero", "Solo questa settimana"], cfg.Calendar.WeekOnly ? 1 : 0);
        Add(Field("Cosa mostrare", _view));
    }

    public override string? Apply()
    {
        Cfg.Calendar = new CalendarSettings { WeekOnly = _view.SelectedIndex == 1 };
        return null;
    }
}

public class TodoPage : SettingsPage
{
    public TodoPage(Config cfg) : base(cfg) => Add(
        Label("Cosa puoi scrivere"),
        new TextBlock
        {
            LineHeight = 22, TextWrapping = TextWrapping.Wrap,
            Text = "domani alle 15 chiamare Mario\nvenerdì riunione alle 9:30\ndentista il 20 dicembre alle 10\nconsegna entro il 15/1\n" +
                   "palestra ogni mercoledì alle 18\naffitto ogni mese il 5\n! importante: con un punto esclamativo davanti",
        },
        Note("Mentre scrivi, sotto la casella vedi giorno e ora capiti. Il nome di un giorno indica sempre il prossimo. " +
             "Un numero come 12.50 accanto a parole come «pagare» o «bolletta» è un prezzo, non un orario."));
}

public class WeatherPage : SettingsPage
{
    readonly TextBlock _chosen = new() { FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 10, 0, 0) };
    readonly TextBox _city = Input("");
    readonly StackPanel _results = new() { Margin = new Thickness(0, 6, 0, 0) };

    public WeatherPage(Config cfg) : base(cfg)
    {
        _city.KeyDown += (_, e) => { if (e.Key == Key.Enter) Search(); };
        var find = Chip("Cerca", "Sky", Search);
        find.Margin = new Thickness(8, 0, 0, 0);
        Add(_chosen, Label("Cerca una città"), Columns([1, 0], _city, find), _results);
        ShowCity();
    }

    void ShowCity() => _chosen.Text = Cfg.Weather is { } p ? $"Città: {p.City}" : "Nessuna città scelta";

    void Message(string text, string color)
    {
        _results.Children.Clear();
        _results.Children.Add(new TextBlock { Text = text, Foreground = Ui.Brush(color) });
    }

    async void Search()
    {
        var name = _city.Text.Trim();
        if (name.Length < 2) return;
        Message("Cerco…", "Sub");
        List<Place> found;
        try { found = await Weather.Search(name); }
        catch (Exception ex)
        {
            Message("Ricerca non riuscita: serve la connessione.", "Coral");
            Store.Log("ricerca città: " + ex.Message);
            return;
        }
        if (found.Count == 0) { Message("Nessuna città trovata.", "Sub"); return; }
        _results.Children.Clear();
        foreach (var p in found)
        {
            var b = new Button { Style = Res<Style>("RowButton"), Content = new TextBlock { Text = $"{p.Name}  ·  {p.Detail}" } };
            b.Click += (_, _) =>
            {
                Cfg.Weather = new WeatherPlace { City = p.Name, Latitude = p.Latitude, Longitude = p.Longitude };
                _results.Children.Clear();
                _city.Clear();
                ShowCity();
            };
            _results.Children.Add(b);
        }
    }
}

public class WaterPage : SettingsPage
{
    readonly TextBox _liters, _sip, _every, _from, _to;

    public WaterPage(Config cfg) : base(cfg)
    {
        var w = cfg.Water;
        _liters = Input(w.Liters.ToString("0.##", CultureInfo.GetCultureInfo("it-IT")));
        _sip = Input(w.SipMl.ToString());
        _every = Input(w.EveryMin.ToString());
        _from = Input(w.From);
        _to = Input(w.To);
        Add(Columns([1, 1], Field("Litri al giorno", _liters), Field("Un sorso (ml)", _sip)),
            Columns([1, 1, 1], Field("Promemoria ogni (minuti)", _every), Field("Dalle", _from), Field("Alle", _to)));
    }

    public override string? Apply()
    {
        if (!double.TryParse(_liters.Text.Trim().Replace('.', ','), NumberStyles.Float, CultureInfo.GetCultureInfo("it-IT"), out var liters)
            || liters is < 0.25 or > 6) return "Litri al giorno: un numero da 0,25 a 6.";
        if (!Number(_sip, 10, 1000, out var sip)) return "Un sorso: da 10 a 1000 ml.";
        if (!Number(_every, 5, 240, out var every)) return "Promemoria: da 5 a 240 minuti.";
        if (!Time(_from, out var from) || !Time(_to, out var to)) return "Orari come 08:30.";
        if (from >= to) return "L'ora di inizio dev'essere prima di quella di fine.";
        Cfg.Water = new WaterSettings { Liters = liters, SipMl = sip, EveryMin = every, From = _from.Text.Trim(), To = _to.Text.Trim() };
        return null;
    }

    static bool Time(TextBox box, out TimeSpan t) =>
        TimeSpan.TryParseExact(box.Text.Trim(), @"h\:mm", CultureInfo.InvariantCulture, out t);
}

public class ClaudePage : SettingsPage
{
    readonly CheckBox _waiting, _done, _sound, _animate;
    readonly TextBox _doneMinutes;

    public ClaudePage(Config cfg) : base(cfg)
    {
        _waiting = Check("Avvisami quando Claude mi fa una domanda o chiede un permesso", cfg.Claude.AlertWaiting);
        _done = Check("Avvisami quando finisce un lavoro", cfg.Claude.AlertDone);
        _sound = Check("Con un suono", cfg.Claude.Sound);
        _animate = Check("Anima la card finché aspetta una mia risposta (al massimo per un'ora)", cfg.Claude.Animate);
        _doneMinutes = Input(cfg.Claude.DoneMinutes.ToString());
        Add(_waiting, _done, _sound, _animate,
            Field("Quando Claude ha finito, la sessione resta nella card per (minuti)", _doneMinutes),
            Note("0 = sparisce appena Claude finisce. Chiudendo la sessione sparisce subito. Con «Quando mostrarla: Sempre» o «Mostra tutte " +
                 "le card» si vedono comunque tutte quelle aperte."),
            Note("Vede le sessioni di Claude Code aperte su questo PC: scheda Code dell'app, terminale ed editor. " +
                 "Non vede le chat normali né le sessioni nel cloud. Mentre hai l'app di Claude in primo piano gli avvisi " +
                 "aspettano. Se togli la card dalla barra («Mostra nella barra») non arrivano."));
    }

    public override string? Apply()
    {
        if (!Number(_doneMinutes, 0, 1440, out var doneMinutes)) return "Sessioni finite: da 0 a 1440 minuti (un giorno).";
        Cfg.Claude = new ClaudeSettings
        {
            AlertWaiting = _waiting.IsChecked == true, AlertDone = _done.IsChecked == true, Sound = _sound.IsChecked == true,
            Animate = _animate.IsChecked == true, DoneMinutes = doneMinutes,
        };
        return null;
    }
}

public class FocusPage : SettingsPage
{
    readonly TextBox _work, _break;

    public FocusPage(Config cfg) : base(cfg)
    {
        _work = Input(cfg.Focus.WorkMin.ToString());
        _break = Input(cfg.Focus.BreakMin.ToString());
        Add(Columns([1, 1], Field("Lavoro (minuti)", _work), Field("Pausa (minuti)", _break)),
            Note("Se il timer sta andando, la nuova durata vale dalla fase successiva."));
    }

    public override string? Apply()
    {
        if (!Number(_work, 1, 180, out var work)) return "Lavoro: da 1 a 180 minuti.";
        if (!Number(_break, 1, 60, out var pause)) return "Pausa: da 1 a 60 minuti.";
        Cfg.Focus = new FocusSettings { WorkMin = work, BreakMin = pause };
        return null;
    }
}

/// <summary>Porte in ascolto e Git radar usano la stessa cartella dei progetti.</summary>
public class PortsPage : SettingsPage
{
    readonly TextBox _root;

    public PortsPage(Config cfg) : base(cfg)
    {
        _root = AddFolder("Cartella dei progetti", cfg.ProjectsRoot);
        Add(Note("Serve a riconoscere a quale progetto appartiene un server. È la stessa di Git radar e dei comandi veloci."));
    }

    public override string? Apply() => ApplyRoot(Cfg, _root);

    public static string? ApplyRoot(Config cfg, TextBox box)
    {
        var path = box.Text.Trim();
        // quella gia' salvata puo' mancare (disco scollegato): non deve bloccare il resto delle impostazioni
        if (path != cfg.ProjectsRoot && path.Length > 0 && !Directory.Exists(Config.Expand(path))) return $"La cartella «{path}» non esiste.";
        cfg.ProjectsRoot = path;
        return null;
    }
}

public class GitPage : SettingsPage
{
    static readonly string[] Clients = ["Nessuno", .. GitClients.Known.Select(k => k.Name), GitClients.Other];

    readonly TextBox _root, _code, _clientPath = Input(""), _clientArgs = Input("");
    readonly ComboBox _client, _click;
    readonly StackPanel _clientFields = new();
    readonly TextBlock _found;

    public GitPage(Config cfg) : base(cfg)
    {
        _root = AddFolder("Cartella dei progetti", cfg.ProjectsRoot);
        Add(Note("Vengono controllati i repository che stanno direttamente qui dentro. È la stessa cartella di Porte in ascolto e dei comandi veloci."));
        _code = Input(cfg.VsCode);
        Add(Label("Programma con cui aprire i progetti (VS Code)"), _code, Note("Se non c'è, il progetto si apre in Esplora file."));

        var g = cfg.GitClient;
        var index = !g.IsSet ? 0 : Array.IndexOf(Clients, g.Name) is > 0 and var i ? i : Clients.Length - 1;
        _client = Combo(Clients, index);
        _clientPath.Text = g.Path;
        _clientArgs.Text = g.Args;
        _click = Combo(["VS Code", "Il client Git"], g.OnClick ? 1 : 0);
        _found = Note("");
        _clientFields.Children.Add(Label("Dove si trova il programma"));
        _clientFields.Children.Add(Columns([1, 0], _clientPath, Icon("\uE838", "Scegli il programma", Browse)));
        _clientFields.Children.Add(_found);
        _clientFields.Children.Add(Columns([1, 1], Field("Argomenti ({repo} = cartella del repository)", _clientArgs), Field("Un clic su un repository apre", _click)));
        _clientFields.Children.Add(Note("Con il tasto destro su un repository puoi sempre scegliere tra client Git, VS Code e cartella. " +
                                        "Nei comandi veloci: «git» e il nome del progetto."));
        Add(Field("Client Git (Fork, GitKraken…)", _client), _clientFields);
        _client.SelectionChanged += (_, _) => Pick(fill: true);
        Pick(fill: false);
    }

    void Pick(bool fill)
    {
        var i = _client.SelectedIndex;
        _clientFields.Visibility = i > 0 ? Visibility.Visible : Visibility.Collapsed;
        var known = i > 0 && i <= GitClients.Known.Length ? GitClients.Known[i - 1] : null;
        if (fill)
        {
            _clientArgs.Text = known?.Args ?? GitClients.Repo;
            _clientPath.Text = known != null ? GitClients.Find(known) : "";
        }
        _found.Text = known == null || _clientPath.Text.Length > 0 ? ""
                    : $"Non trovo {known.Name} nei soliti posti: indica tu dov'è il programma.";
    }

    void Browse()
    {
        var d = new OpenFileDialog { Filter = "Programmi|*.exe" };
        if (File.Exists(Config.Expand(_clientPath.Text))) d.InitialDirectory = Path.GetDirectoryName(Config.Expand(_clientPath.Text));
        if (d.ShowDialog(Window.GetWindow(this)) == true) { _clientPath.Text = d.FileName; _found.Text = ""; }
    }

    public override string? Apply()
    {
        Cfg.VsCode = _code.Text.Trim();
        if (_client.SelectedIndex == 0) Cfg.GitClient = new GitClientSettings();
        else
        {
            var path = _clientPath.Text.Trim().Trim('"');
            var args = _clientArgs.Text.Trim();
            if (!File.Exists(Config.Expand(path))) return path.Length == 0 ? "Client Git: indica dove si trova il programma." : $"Client Git: «{path}» non esiste.";
            if (!args.Contains("{repo}")) return "Client Git: negli argomenti serve {repo}, al posto della cartella del repository.";
            Cfg.GitClient = new GitClientSettings { Name = Clients[_client.SelectedIndex], Path = path, Args = args, OnClick = _click.SelectedIndex == 1 };
        }
        return PortsPage.ApplyRoot(Cfg, _root);
    }
}

public class ServicesPage : SettingsPage
{
    readonly StackPanel _rows = new();
    readonly List<(FrameworkElement Row, TextBox Name, ComboBox Kind, TextBox Value)> _items = [];

    public ServicesPage(Config cfg) : base(cfg)
    {
        Add(Label("Nome, tipo e numero della porta (o nome della pipe)"), _rows,
            Chip("+ Aggiungi un servizio", "Mint", () => AddRow(new ServiceDef())));
        foreach (var s in cfg.Services) AddRow(s);
    }

    void AddRow(ServiceDef s)
    {
        var tcp = s.Kind == "tcp";
        var name = Input(s.Name);
        var kind = Combo(["Porta TCP", "Named pipe"], tcp ? 0 : 1);
        var value = Input(!tcp ? s.Pipe : s.Port > 0 ? s.Port.ToString() : "");
        Grid row = null!;
        row = Columns([3, 2, 3, 0], name, kind, value, Icon("", "Togli", () =>
        {
            _rows.Children.Remove(row);
            _items.RemoveAll(i => i.Row == row);
        }));
        row.Margin = new Thickness(0, 0, 0, 8);
        _rows.Children.Add(row);
        _items.Add((row, name, kind, value));
    }

    public override string? Apply()
    {
        var list = new List<ServiceDef>();
        foreach (var (_, name, kind, value) in _items)
        {
            string n = name.Text.Trim(), v = value.Text.Trim();
            if (n.Length == 0 && v.Length == 0) continue;  // riga lasciata vuota
            if (n.Length == 0) return "Ogni servizio ha bisogno di un nome.";
            var port = 0;
            if (kind.SelectedIndex == 0 && !Number(value, 1, 65535, out port)) return $"{n}: la porta è un numero da 1 a 65535.";
            if (v.Length == 0) return $"{n}: manca il nome della pipe.";
            list.Add(kind.SelectedIndex == 0 ? new() { Name = n, Kind = "tcp", Port = port } : new() { Name = n, Kind = "pipe", Pipe = v });
        }
        Cfg.Services = list;
        return null;
    }
}

public class ActionsPage : SettingsPage
{
    static readonly (string Kind, string Text, string Glyph)[] Kinds =
        [("process", "Programma", ""), ("folder", "Cartella", ""), ("file", "File", ""), ("url", "Indirizzo", "")];

    readonly StackPanel _rows = new();
    readonly List<(FrameworkElement Row, TextBox Label, ComboBox Kind, TextBox Target, ActionDef Old)> _items = [];

    public ActionsPage(Config cfg) : base(cfg)
    {
        Add(Label("Nome, tipo e cosa aprire"), _rows, Chip("+ Aggiungi un'azione", "Mint", () => AddRow(new ActionDef { Kind = "process" })));
        foreach (var a in cfg.Actions) AddRow(a);
    }

    void AddRow(ActionDef a)
    {
        var label = Input(a.Label);
        var kind = Combo(Kinds.Select(k => k.Text), Math.Max(0, Array.FindIndex(Kinds, k => k.Kind == a.Kind)));
        var target = Input(a.Target);
        Grid row = null!;
        row = Columns([3, 2.6, 5, 0, 0], label, kind, target, Icon("", "Sfoglia", () => Browse(kind, target)), Icon("", "Togli", () =>
        {
            _rows.Children.Remove(row);
            _items.RemoveAll(i => i.Row == row);
        }));
        row.Margin = new Thickness(0, 0, 0, 8);
        _rows.Children.Add(row);
        _items.Add((row, label, kind, target, a));
    }

    void Browse(ComboBox kind, TextBox target)
    {
        var owner = Window.GetWindow(this);
        var k = Kinds[kind.SelectedIndex].Kind;
        if (k == "folder")
        {
            var d = new OpenFolderDialog();
            if (d.ShowDialog(owner) == true) target.Text = d.FolderName;
            return;
        }
        var f = new OpenFileDialog { Filter = k == "process" ? "Programmi|*.exe|Tutti i file|*.*" : "Tutti i file|*.*" };
        if (f.ShowDialog(owner) != true) return;
        target.Text = f.FileName;
        if (k == "url") kind.SelectedIndex = Array.FindIndex(Kinds, x => x.Kind == "file");
    }

    public override string? Apply()
    {
        var list = new List<ActionDef>();
        foreach (var (_, label, kind, target, old) in _items)
        {
            string l = label.Text.Trim(), t = target.Text.Trim();
            if (l.Length == 0 && t.Length == 0) continue;
            if (l.Length == 0 || t.Length == 0) return $"Azione «{l}{t}»: servono sia il nome sia cosa aprire.";
            var k = Kinds[kind.SelectedIndex];
            list.Add(new() { Label = l, Kind = k.Kind, Target = t, Glyph = old.Glyph.Length > 0 && old.Kind == k.Kind ? old.Glyph : k.Glyph });
        }
        Cfg.Actions = list;
        return null;
    }
}
