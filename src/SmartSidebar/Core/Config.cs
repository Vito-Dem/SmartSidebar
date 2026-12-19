namespace SmartSidebar.Core;

public record CardInfo(string Id, string Title, string Glyph, string Color, string About);

public class CardSetting
{
    public string Id { get; set; } = "";
    public bool Show { get; set; } = true;
    /// <summary>Sempre a schermo, anche senza niente da dire; null = come di partenza per quella card.</summary>
    public bool? Always { get; set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public bool OnlyWhenUseful => Smart.Cards.ContainsKey(Id) && !(Always ?? Smart.AlwaysByDefault.Contains(Id));
}

public class WeatherPlace
{
    public string City { get; set; } = "";
    public double Latitude { get; set; }
    public double Longitude { get; set; }
}

public class CalendarSettings
{
    /// <summary>Solo la settimana di oggi invece del mese intero.</summary>
    public bool WeekOnly { get; set; }
}

public class FocusSettings
{
    public int WorkMin { get; set; } = 25;
    public int BreakMin { get; set; } = 5;
}

public class WaterSettings
{
    public double Liters { get; set; } = 2.0;
    public int SipMl { get; set; } = 50;
    public int EveryMin { get; set; } = 30;
    public string From { get; set; } = "08:30";
    public string To { get; set; } = "19:30";
}

/// <summary>Servizio da controllare: porta TCP locale aperta oppure named pipe esistente.</summary>
public class ServiceDef
{
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "tcp";
    public int Port { get; set; }
    public string Pipe { get; set; } = "";
}

/// <summary>Azione rapida: Kind = process (eseguibile), folder, file o url.</summary>
public class ActionDef
{
    public string Label { get; set; } = "";
    public string Glyph { get; set; } = "";
    public string Kind { get; set; } = "url";
    public string Target { get; set; } = "";
}

public class Config
{
    public static readonly CardInfo[] AllCards =
    [
        new("calendario", "Calendario", "", "Peach", "Il mese o la settimana in corso, con oggi evidenziato."),
        new("dafare", "Da fare", "", "Mint", "Scrivi in italiano cosa c'è da fare e quando; all'orario arriva un avviso."),
        new("meteo", "Meteo", "", "Sky", "Il tempo di oggi nella tua città, da Open-Meteo."),
        new("claude", "Claude", "\uE8BD", "Peach", "Le sessioni di Claude Code aperte su questo PC, con un avviso quando Claude ti sta aspettando."),
        new("acqua", "Acqua", "", "Sky", "La bottiglia del giorno, con un promemoria quando è ora di bere."),
        new("schermo", "Schermo e audio", "", "Lilac", "Volume, luminosità degli schermi e luce calda per la sera."),
        new("musica", "Musica", "", "Rose", "Il brano in riproduzione in qualsiasi lettore, con i comandi."),
        new("posta", "Posta", "", "Sky", "Le ultime mail di tutti i tuoi account, via IMAP. In sola lettura: niente viene segnato come letto."),
        new("focus", "Focus", "", "Coral", "Timer per lavorare concentrati, alternato alle pause."),
        new("pc", "Il tuo PC", "", "Lilac", "CPU, memoria e disco."),
        new("rete", "Rete", "", "Sky", "Velocità di download e upload."),
        new("servizi", "Servizi", "", "Mint", "Mostra se i tuoi servizi locali sono accesi."),
        new("porte", "Porte in ascolto", "", "Peach", "I server di sviluppo in ascolto su questo PC; un clic li apre nel browser."),
        new("git", "Git radar", "", "Butter", "I repository con modifiche o commit da mandare."),
        new("appunti", "Appunti", "", "Butter", "Un blocco note che si salva da solo."),
        new("azioni", "Azioni rapide", "", "Rose", "Pulsanti per aprire programmi, cartelle e siti."),
    ];

    static readonly string[] HiddenByDefault = ["rete", "servizi", "porte", "git"];

    public string UserName { get; set; } = "";
    /// <summary>Scorciatoie in tutto Windows; vuote = disattivate.</summary>
    public string ToggleKey { get; set; } = "Ctrl+Alt+S";
    public string PaletteKey { get; set; } = "Ctrl+Alt+J";
    /// <summary>Schermo della barra (\\.\DISPLAY2); vuoto o scollegato = il principale.</summary>
    public string Screen { get; set; } = "";
    /// <summary>Bordo destro invece del sinistro.</summary>
    public bool RightSide { get; set; }
    /// <summary>Dopo quanti secondi spariscono gli avvisi; 0 = restano finche' non li chiudi.</summary>
    public int ToastSeconds { get; set; } = 6;
    /// <summary>Cerca le nuove versioni nelle release di GitHub.</summary>
    public bool CheckUpdates { get; set; } = true;
    public string ProjectsRoot { get; set; } = @"%USERPROFILE%\Documents\GitHub";
    public string VsCode { get; set; } = @"%LOCALAPPDATA%\Programs\Microsoft VS Code\Code.exe";
    /// <summary>Fork, GitKraken o un altro programma per i repository, accanto a VS Code.</summary>
    public GitClientSettings GitClient { get; set; } = new();
    public WeatherPlace? Weather { get; set; }
    public WaterSettings Water { get; set; } = new();
    public CalendarSettings Calendar { get; set; } = new();
    public FocusSettings Focus { get; set; } = new();
    public MailSettings Mail { get; set; } = new();
    public ClaudeSettings Claude { get; set; } = new();
    public List<ServiceDef> Services { get; set; } = [];
    public List<ActionDef> Actions { get; set; } =
    [
        new() { Label = "Esplora file", Glyph = "", Kind = "process", Target = @"%WINDIR%\explorer.exe" },
        new() { Label = "Documenti", Glyph = "", Kind = "folder", Target = "shell:Personal" },
        new() { Label = "Download", Glyph = "", Kind = "folder", Target = "shell:Downloads" },
        new() { Label = "Screenshot", Glyph = "", Kind = "url", Target = "ms-screenclip:" },
        new() { Label = "Calcolatrice", Glyph = "", Kind = "url", Target = "calculator:" },
        new() { Label = "Impostazioni", Glyph = "", Kind = "url", Target = "ms-settings:" },
    ];
    public List<CardSetting> Cards { get; set; } = [];
    public bool FirstRun { get; set; } = true;

    /// <summary>Solo per la finestra delle impostazioni: vedi <see cref="Autostart"/>.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool StartWithWindows { get; set; }

    public static Config Current { get; private set; } = Store.Load<Config>("config.json");

    public static void Save(Config c)
    {
        Store.Save("config.json", c);
        Current = c;
    }

    /// <summary>Card nell'ordine scelto; quelle nuove (o mai salvate) in fondo.</summary>
    public List<CardSetting> CardLayout()
    {
        var known = AllCards.Select(c => c.Id).ToHashSet();
        var list = Cards.Where(c => known.Contains(c.Id)).DistinctBy(c => c.Id)
                        .Select(c => new CardSetting { Id = c.Id, Show = c.Show, Always = c.Always }).ToList();
        list.AddRange(AllCards.Where(c => list.All(x => x.Id != c.Id))
                              .Select(c => new CardSetting { Id = c.Id, Show = !HiddenByDefault.Contains(c.Id) }));
        return list;
    }

    public static string Expand(string path) => Environment.ExpandEnvironmentVariables(path ?? "");
}

/// <summary>Contatori di oggi (acqua, pomodori), azzerati ogni giorno.</summary>
public class Today
{
    public string Date { get; set; } = "";
    public int WaterMl { get; set; }
    public DateTime? LastDrink { get; set; }
    public int Pomodori { get; set; }

    static Today? _cur;

    public static Today Get()
    {
        var d = DateTime.Today.ToString("yyyy-MM-dd");
        _cur ??= Store.Load<Today>("oggi.json");
        if (_cur.Date != d) _cur = new Today { Date = d };
        return _cur;
    }

    public static void Update(Action<Today> change)
    {
        var t = Get();
        change(t);
        Store.Save("oggi.json", t);
    }
}
