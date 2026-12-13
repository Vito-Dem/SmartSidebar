namespace SmartSidebar.Core;

public record CardInfo(string Id, string Title, string Glyph, string Color);

public class CardSetting
{
    public string Id { get; set; } = "";
    public bool Show { get; set; } = true;
}

public class WeatherPlace
{
    public string City { get; set; } = "";
    public double Latitude { get; set; }
    public double Longitude { get; set; }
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
        new("calendario", "Calendario", "", "Peach"),
        new("dafare", "Da fare", "", "Mint"),
        new("meteo", "Meteo", "", "Sky"),
        new("acqua", "Acqua", "", "Sky"),
        new("schermo", "Schermo e audio", "", "Lilac"),
        new("musica", "Musica", "", "Rose"),
        new("posta", "Posta", "", "Sky"),
        new("focus", "Focus", "", "Coral"),
        new("pc", "Il tuo PC", "", "Lilac"),
        new("rete", "Rete", "", "Sky"),
        new("servizi", "Servizi", "", "Mint"),
        new("porte", "Porte in ascolto", "", "Peach"),
        new("git", "Git radar", "", "Butter"),
        new("appunti", "Appunti", "", "Butter"),
        new("azioni", "Azioni rapide", "", "Rose"),
    ];

    static readonly string[] HiddenByDefault = ["rete", "servizi", "porte", "git"];

    public string UserName { get; set; } = "";
    public string ProjectsRoot { get; set; } = @"%USERPROFILE%\Documents\GitHub";
    public string VsCode { get; set; } = @"%LOCALAPPDATA%\Programs\Microsoft VS Code\Code.exe";
    public WeatherPlace? Weather { get; set; }
    public WaterSettings Water { get; set; } = new();
    public List<ServiceDef> Services { get; set; } = [];
    public List<ActionDef> Actions { get; set; } =
    [
        new() { Label = "Esplora file", Glyph = "", Kind = "process", Target = @"%WINDIR%\explorer.exe" },
        new() { Label = "Documenti", Glyph = "", Kind = "folder", Target = @"%USERPROFILE%\Documents" },
        new() { Label = "Download", Glyph = "", Kind = "folder", Target = @"%USERPROFILE%\Downloads" },
        new() { Label = "Screenshot", Glyph = "", Kind = "url", Target = "ms-screenclip:" },
        new() { Label = "Calcolatrice", Glyph = "", Kind = "url", Target = "calculator:" },
        new() { Label = "Impostazioni", Glyph = "", Kind = "url", Target = "ms-settings:" },
    ];
    public List<CardSetting> Cards { get; set; } = [];
    public bool FirstRun { get; set; } = true;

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
                        .Select(c => new CardSetting { Id = c.Id, Show = c.Show }).ToList();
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
