using System.Globalization;
using System.Text.RegularExpressions;

namespace SmartSidebar.Core;

public class Repeat
{
    public string Kind { get; set; } = "";  // daily, weekdays, weekly, monthly
    public int Wd { get; set; }              // weekly: 0 = lunedi'
    public int Md { get; set; } = 1;         // monthly: giorno del mese

    public override bool Equals(object? o) => o is Repeat r && r.Kind == Kind && r.Wd == Wd && r.Md == Md;
    public override int GetHashCode() => HashCode.Combine(Kind, Wd, Md);
}

public class TodoItem
{
    public long Id { get; set; }
    public string Text { get; set; } = "";
    public string? Time { get; set; }
    public string Day { get; set; } = "";
    public bool Done { get; set; }
    public string? DoneDay { get; set; }
    public bool Star { get; set; }
    public Repeat? Rep { get; set; }
    public bool Reminded { get; set; }
    public DateTime? Snooze { get; set; }
    public long? NextId { get; set; }
}

public record ParsedTodo(string Text, string? Time, DateOnly Day, bool Star, Repeat? Rep, bool ExplicitDay);

/// <summary>
/// Le cose da fare, in dafare.json. Quelle non finite passano al giorno dopo da sole; quelle che si ripetono,
/// quando le spunti, ricompaiono alla volta dopo.
/// </summary>
public class Todos
{
    public static readonly Todos Instance = new();
    public static readonly string[] Giorni = ["lunedì", "martedì", "mercoledì", "giovedì", "venerdì", "sabato", "domenica"];

    const RegexOptions I = RegexOptions.IgnoreCase;
    static readonly Regex TAlle = new(@"\s*\b(?:alle|ore|h)\s*(\d{1,2})(?:[:.](\d{2}))?\b", I);
    static readonly Regex THead = new(@"^\s*(\d{1,2})[:.](\d{2})\b\s*");
    static readonly Regex TTail = new(@"\s*\b(\d{1,2})[:.](\d{2})\s*$");
    static readonly Regex TDay = new(@"^\s*(oggi|domani|dopodomani)\b\s*|\s*\b(oggi|domani|dopodomani)\s*$", I);
    static readonly Regex RWork = new(@"\s*\b(?:ogni\s+giorno\s+(?:lavorativo|feriale)|nei\s+giorni\s+(?:feriali|lavorativi)|dal\s+luned[iì]\s+al\s+venerd[iì])\b", I);
    static readonly Regex RDay = new(@"\s*\b(?:ogni\s+giorno|tutti\s+i\s+giorni)\b", I);
    static readonly Regex RWeek = new(@"\s*\bogni\s+(luned[iì]|marted[iì]|mercoled[iì]|gioved[iì]|venerd[iì]|sabato|domenica|settimana)\b", I);
    static readonly Regex RMonth = new(@"\s*\b(?:ogni\s+mese(?:\s+il)?(?:\s+(\d{1,2}))?|il\s+(\d{1,2})\s+di\s+ogni\s+mese|ogni\s+(\d{1,2})\s+del\s+mese)\b", I);

    public List<TodoItem> Items { get; private set; }

    /// <summary>Qualcosa e' cambiato (anche da fuori la card: posta, comandi veloci).</summary>
    public event Action? Changed;

    Todos()
    {
        var old = Key(Today.AddDays(-14));
        Items = Store.Load<List<TodoItem>>("dafare.json")
                     .Where(t => !(t.Done && string.CompareOrdinal(t.DoneDay ?? "", old) < 0)).ToList();
    }

    static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);
    static string Key(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    static int Wd(DateOnly d) => ((int)d.DayOfWeek + 6) % 7;

    // ---- testo libero -> cosa da fare

    static string Cut(string text, Match m) => text[..m.Index] + " " + text[(m.Index + m.Length)..];

    public static bool RepMatches(Repeat r, DateOnly d) => r.Kind switch
    {
        "daily" => true,
        "weekdays" => Wd(d) < 5,
        "weekly" => Wd(d) == r.Wd,
        "monthly" => d.Day == Math.Min(r.Md, DateTime.DaysInMonth(d.Year, d.Month)),
        _ => false,
    };

    /// <summary>Il primo giorno (da start in poi) in cui la cosa si ripete.</summary>
    public static DateOnly RepNext(Repeat r, DateOnly start, bool inclusive = true)
    {
        var d = inclusive ? start : start.AddDays(1);
        for (var i = 0; i < 400 && !RepMatches(r, d); i++) d = d.AddDays(1);
        return d;
    }

    public static string RepText(Repeat r) => r.Kind switch
    {
        "daily" => "ogni giorno",
        "weekdays" => "ogni giorno lavorativo",
        "weekly" => "ogni " + Giorni[r.Wd],
        "monthly" => $"ogni mese il {r.Md}",
        _ => "",
    };

    /// <summary>"! domani 15:00 chiamare il Comune ogni lunedì" -> testo, orario, giorno, importante, ripetizione.</summary>
    public static ParsedTodo Parse(string raw, DateOnly? today = null)
    {
        var day = today ?? Today;
        var s = raw.Trim();
        var star = false;
        if (s.StartsWith('!')) { star = true; s = s.Trim('!', ' ').Trim(); }
        else if (s.EndsWith(" !")) { star = true; s = s[..^2]; }
        var text = s;

        Repeat? rep = null;
        Match m;
        if ((m = RWork.Match(text)).Success) { rep = new() { Kind = "weekdays" }; text = Cut(text, m); }
        else if ((m = RMonth.Match(text)).Success)
        {
            var g = new[] { m.Groups[1], m.Groups[2], m.Groups[3] }.FirstOrDefault(x => x.Success);
            rep = new() { Kind = "monthly", Md = Math.Clamp(g != null ? int.Parse(g.Value) : day.Day, 1, 31) };
            text = Cut(text, m);
        }
        else if ((m = RWeek.Match(text)).Success)
        {
            var w = m.Groups[1].Value.ToLowerInvariant();
            var wd = w == "settimana" ? Wd(day) : Array.FindIndex(Giorni, g => g[..4] == w[..4]);
            rep = new() { Kind = "weekly", Wd = wd };
            text = Cut(text, m);
        }
        else if ((m = RDay.Match(text)).Success) { rep = new() { Kind = "daily" }; text = Cut(text, m); }

        var explicitDay = false;
        if ((m = TDay.Match(text)).Success)
        {
            var word = (m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).ToLowerInvariant();
            day = day.AddDays(word switch { "oggi" => 0, "domani" => 1, _ => 2 });
            text = Cut(text, m);
            explicitDay = true;
        }

        string? time = null;
        foreach (var rx in new[] { THead, TAlle, TTail })
        {
            m = rx.Match(text);
            if (!m.Success) continue;
            int h = int.Parse(m.Groups[1].Value), mi = m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : 0;
            if (h < 24 && mi < 60)
            {
                time = $"{h:00}:{mi:00}";
                text = Cut(text, m);
                break;
            }
        }
        if (rep != null) day = RepNext(rep, day);
        return new(string.Join(' ', text.Split(' ', StringSplitOptions.RemoveEmptyEntries)), time, day, star, rep, explicitDay);
    }

    // ---- elenco

    void Save()
    {
        Store.Save("dafare.json", Items);
        Changed?.Invoke();
    }

    long NewId()
    {
        var n = DateTimeOffset.Now.ToUnixTimeMilliseconds();
        while (Items.Any(t => t.Id == n)) n++;
        return n;
    }

    public TodoItem? Get(long id) => Items.FirstOrDefault(t => t.Id == id);

    public TodoItem? Add(string raw)
    {
        var p = Parse(raw);
        if (p.Text.Length == 0) return null;
        var t = new TodoItem { Id = NewId(), Text = p.Text, Time = p.Time, Day = Key(p.Day), Star = p.Star, Rep = p.Rep };
        Items.Add(t);
        Save();
        return t;
    }

    /// <summary>La riga come la si scriverebbe: per modificarla.</summary>
    public static string AsText(TodoItem t)
    {
        var parts = new List<string>();
        if (t.Star) parts.Add("!");
        if (t.Time != null) parts.Add(t.Time);
        parts.Add(t.Text);
        if (t.Rep != null) parts.Add(RepText(t.Rep));
        return string.Join(' ', parts);
    }

    public void Edit(long id, string raw)
    {
        var t = Get(id);
        var p = Parse(raw);
        if (t == null || p.Text.Length == 0) return;
        if (p.Time != t.Time) { t.Reminded = false; t.Snooze = null; }
        if (p.ExplicitDay || (p.Rep != null && !p.Rep.Equals(t.Rep))) t.Day = Key(p.Day);
        (t.Text, t.Time, t.Star, t.Rep) = (p.Text, p.Time, p.Star, p.Rep);
        Save();
    }

    public void Toggle(long id)
    {
        var t = Get(id);
        if (t == null) return;
        t.Done = !t.Done;
        t.DoneDay = t.Done ? Key(Today) : null;
        if (t.Done && t.Rep != null)  // si ripete: la prossima volta compare da sola
        {
            var start = DateOnly.Parse(t.Day, CultureInfo.InvariantCulture);
            var next = new TodoItem
            {
                Id = NewId(), Text = t.Text, Time = t.Time, Star = t.Star, Rep = t.Rep,
                Day = Key(RepNext(t.Rep, start > Today ? start : Today, inclusive: false)),
            };
            Items.Add(next);
            t.NextId = next.Id;
        }
        else if (!t.Done && t.NextId is long nid)  // tolta la spunta: tolgo anche la copia della volta dopo
        {
            Items.RemoveAll(x => x.Id == nid && !x.Done);
            t.NextId = null;
        }
        Save();
    }

    public void SetStar(long id, bool on) => Change(id, t => t.Star = on);
    public void StopRepeat(long id) => Change(id, t => t.Rep = null);
    public void Remove(long id) { Items.RemoveAll(t => t.Id == id); Save(); }
    public void Reminded(long id) => Change(id, t => t.Reminded = true);
    public void SnoozeMinutes(long id, int min) => Change(id, t => { t.Snooze = DateTime.Now.AddMinutes(min); t.Reminded = false; });

    public void Tomorrow(long id) => Change(id, t =>
    {
        t.Day = Key(Today.AddDays(1));
        t.Reminded = false;
        t.Snooze = null;
    });

    void Change(long id, Action<TodoItem> act)
    {
        var t = Get(id);
        if (t == null) return;
        act(t);
        Save();
    }

    /// <summary>Quelle di oggi (comprese le non finite dei giorni prima): importanti, per orario, poi le fatte.</summary>
    public List<TodoItem> ForToday()
    {
        var d = Key(Today);
        var vis = Items.Where(t => string.CompareOrdinal(t.Day, d) <= 0 && (!t.Done || t.DoneDay == d)).ToList();
        return vis.Where(t => !t.Done).OrderBy(t => !t.Star).ThenBy(t => t.Time ?? "99").ThenBy(t => t.Id)
                  .Concat(vis.Where(t => t.Done)).ToList();
    }

    public int LaterCount()
    {
        var d = Key(Today);
        return Items.Count(t => string.CompareOrdinal(t.Day, d) > 0 && !t.Done);
    }

    /// <summary>La prima cosa con orario arrivata adesso e non ancora ricordata.</summary>
    public TodoItem? Due(DateTime now)
    {
        var d = Key(DateOnly.FromDateTime(now));
        foreach (var t in ForToday())
        {
            if (t.Done || t.Time == null || t.Reminded || t.Day != d) continue;
            var at = now.Date + TimeSpan.Parse(t.Time, CultureInfo.InvariantCulture);
            if (t.Snooze is DateTime sn && sn > at) at = sn;
            if (now >= at) return t;
        }
        return null;
    }

    /// <summary>Controllo del riconoscimento del testo: dotnet run -- --selftest (codice d'uscita 0 = ok).</summary>
    public static void SelfCheck()
    {
        var mon = new DateOnly(2026, 12, 7);  // lunedi'
        void Check(bool ok, string what) { if (!ok) throw new Exception("selftest: " + what); }

        var p = Parse("! domani 15:00 chiamare il Comune", mon);
        Check(p is { Star: true, Time: "15:00", Text: "chiamare il Comune", ExplicitDay: true } && p.Day == mon.AddDays(1), "domani+ora");
        p = Parse("palestra alle 18 ogni mercoledì", mon);
        Check(p.Time == "18:00" && p.Rep is { Kind: "weekly", Wd: 2 } && p.Day == mon.AddDays(2) && p.Text == "palestra", "settimanale");
        p = Parse("bollette ogni mese il 31", new DateOnly(2027, 2, 1));
        Check(p.Rep is { Kind: "monthly", Md: 31 } && p.Day == new DateOnly(2027, 2, 28), "mensile fine mese");
        p = Parse("stand-up ogni giorno lavorativo 9.30", new DateOnly(2026, 12, 12));  // sabato
        Check(p.Rep?.Kind == "weekdays" && p.Time == "09:30" && p.Day == new DateOnly(2026, 12, 14), "lavorativi");
        p = Parse("comprare il pane !", mon);
        Check(p is { Star: true, Text: "comprare il pane", Time: null, Rep: null }, "importante in fondo");
        Check(AsText(new TodoItem { Star = true, Time = "15:00", Text = "x", Rep = new() { Kind = "daily" } }) == "! 15:00 x ogni giorno", "as text");
    }
}
