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
    static readonly string[] Mesi = ["gennaio", "febbraio", "marzo", "aprile", "maggio", "giugno", "luglio", "agosto",
                                     "settembre", "ottobre", "novembre", "dicembre"];
    const string GiornoRx = @"luned[iì]|marted[iì]|mercoled[iì]|gioved[iì]|venerd[iì]|sabato|domenica";

    static readonly Regex TAlle = new(@"\s*\b(?:alle|ore|h)\s*(\d{1,2})(?:[:.](\d{2}))?\b", I);
    static readonly Regex THead = new(@"^\s*(\d{1,2})([:.])(\d{2})\b(?![./])\s*");
    static readonly Regex TTail = new(@"\s*(?<![\d./,])\b(\d{1,2})([:.])(\d{2})\s*$");
    // "12.50" accanto a queste parole e' un prezzo, non un orario
    static readonly Regex Money = new(@"€|\b(?:eur|euro|pag\w+|bollett\w+|cost\w+|prezz\w+|compr\w+|fattur\w+|bonific\w+|rat[ae]|sold[io]|rimbors\w+|versa\w*|ricaric\w+|spes[ae])\b", I);

    // un giorno vale all'inizio o alla fine; "cena di venerdì" e "da domani" restano testo
    const string Prima = @"\s*(?<!\b(?:di|del|da|dal|a)\s+)\b(?:(?:per|entro)\s+)?";
    static readonly Regex TDay = Edge("(oggi|domani|dopodomani)");
    static readonly Regex TWeekday = Edge($@"(?:prossim[ao]\s+)?({GiornoRx})(?:\s+(?:prossim[ao]|(\d{{1,2}})(?![\d:.,/%])))?");
    static readonly Regex TNumDate = Edge(@"(?:il\s+)?(\d{1,2})/(\d{1,2})(?:/(\d{4}|\d{2}))?(?![\d/])");
    static readonly Regex TMonthDay = Edge(@"il\s+(\d{1,2})(?![\d:.,/%°])");
    // con il mese scritto per esteso non ci sono dubbi: vale ovunque
    static readonly Regex TDate = new($@"\s*\b(?:(?:per|entro)\s+)?(?:(?:{GiornoRx})\s+)?(?:il\s+)?(\d{{1,2}})°?\s+({string.Join('|', Mesi)})(?:\s+(\d{{4}}))?\b", I);

    static Regex Edge(string core) => new($@"^\s*(?:(?:per|entro)\s+)?{core}\b\s*|{Prima}{core}\s*$", I);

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
            var wd = w == "settimana" ? Wd(day) : WeekdayIndex(w);
            rep = new() { Kind = "weekly", Wd = wd };
            text = Cut(text, m);
        }
        else if ((m = RDay.Match(text)).Success) { rep = new() { Kind = "daily" }; text = Cut(text, m); }

        // il giorno puo' stare prima o dopo l'orario: "domani 15:00 ...", "... alle 15 di venerdì"
        var explicitDay = TakeDay(ref text, ref day);
        var time = TakeTime(ref text);
        if (!explicitDay) explicitDay = TakeDay(ref text, ref day);
        if (rep != null) day = RepNext(rep, day);
        return new(string.Join(' ', text.Split(' ', StringSplitOptions.RemoveEmptyEntries)), time, day, star, rep, explicitDay);
    }

    static string Group(Match m, params int[] groups) =>
        groups.Select(g => m.Groups[g]).FirstOrDefault(g => g.Success)?.Value ?? "";

    static bool TakeDay(ref string text, ref DateOnly day)
    {
        var today = day;
        Match m;
        DateOnly? found = null;
        if ((m = TDate.Match(text)).Success)
        {
            var month = Array.IndexOf(Mesi, m.Groups[2].Value.ToLowerInvariant()) + 1;
            found = DateFor(today, int.Parse(m.Groups[1].Value), month, m.Groups[3].Value);
        }
        // negli altri casi i gruppi sono doppi: prima quelli di inizio frase, poi quelli di fine frase
        if (found == null && (m = TNumDate.Match(text)).Success)
            found = DateFor(today, int.Parse(Group(m, 1, 4)), int.Parse(Group(m, 2, 5)), Group(m, 3, 6));
        if (found == null && (m = TDay.Match(text)).Success)
            found = today.AddDays(Group(m, 1, 2).ToLowerInvariant() switch { "oggi" => 0, "domani" => 1, _ => 2 });
        if (found == null && (m = TWeekday.Match(text)).Success)
        {
            var wd = WeekdayIndex(Group(m, 1, 3));
            var next = today.AddDays((wd - Wd(today) + 6) % 7 + 1);  // detto di lunedi', "lunedi'" e' quello dopo
            var number = Group(m, 2, 4);
            if (number.Length == 0) found = next;
            else  // "venerdì 18": solo se il 18 cade davvero di venerdi'
                for (var d = today; d < today.AddDays(400) && found == null; d = d.AddDays(1))
                    if (d.Day == int.Parse(number) && Wd(d) == wd) found = d;
        }
        if (found == null && (m = TMonthDay.Match(text)).Success)
        {
            var n = int.Parse(Group(m, 1, 2));
            for (var d = today; d < today.AddDays(62) && found == null; d = d.AddDays(1))
                if (d.Day == n) found = d;
        }
        if (found == null) return false;
        day = found.Value;
        text = Cut(text, m);
        return true;
    }

    /// <summary>Senza anno e' la prossima volta che capita; null se la data non esiste.</summary>
    static DateOnly? DateFor(DateOnly today, int d, int month, string year)
    {
        if (month is < 1 or > 12 || d < 1) return null;
        if (year.Length > 0)
        {
            var y = int.Parse(year) is var n && n < 100 ? 2000 + n : n;
            return y >= 1 && d <= DateTime.DaysInMonth(y, month) ? new DateOnly(y, month, d) : null;
        }
        for (var y = today.Year; y < today.Year + 9; y++)  // 29 febbraio: fino a 8 anni
            if (d <= DateTime.DaysInMonth(y, month) && new DateOnly(y, month, d) >= today) return new DateOnly(y, month, d);
        return null;
    }

    static int WeekdayIndex(string name) => Array.FindIndex(Giorni, g => g[..4] == name.ToLowerInvariant()[..4]);

    static string? TakeTime(ref string text)
    {
        var price = Money.IsMatch(text);
        foreach (var (rx, bare) in new[] { (THead, true), (TAlle, false), (TTail, true) })
        {
            var m = rx.Match(text);
            if (!m.Success || (bare && price && m.Groups[2].Value == ".")) continue;
            var min = m.Groups[bare ? 3 : 2];
            int h = int.Parse(m.Groups[1].Value), mi = min.Success ? int.Parse(min.Value) : 0;
            if (h >= 24 || mi >= 60) continue;
            text = Cut(text, m);
            return $"{h:00}:{mi:00}";
        }
        return null;
    }

    // ---- elenco (solo dal thread dell'interfaccia)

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
        return p.Text.Length == 0 ? null
             : Add(new TodoItem { Text = p.Text, Time = p.Time, Day = Key(p.Day), Star = p.Star, Rep = p.Rep });
    }

    /// <summary>Testo preso com'e', senza cercarci dentro orari e giorni (es. l'oggetto di una mail).</summary>
    public TodoItem AddPlain(string text, bool star = false, int inDays = 0) =>
        Add(new TodoItem { Text = text, Star = star, Day = Key(Today.AddDays(inDays)) });

    TodoItem Add(TodoItem t)
    {
        t.Id = NewId();
        t.Reminded = DueAt(t) <= DateTime.Now;  // orario gia' passato quando la scrivi: niente avviso
        Items.Add(t);
        Save();
        return t;
    }

    /// <summary>La riga come la si scriverebbe: per modificarla.</summary>
    public static string AsText(TodoItem t)
    {
        var parts = new List<string>();
        if (t.Star) parts.Add("!");
        if (IsLater(t)) parts.Add(DayOf(t).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture));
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
        var (day, time) = (t.Day, t.Time);
        // una cosa in ritardo resta al suo giorno, a meno che non se ne scriva un altro
        if (p.ExplicitDay || IsLater(t) || (p.Rep != null && !p.Rep.Equals(t.Rep))) t.Day = Key(p.Day);
        (t.Text, t.Time, t.Star, t.Rep) = (p.Text, p.Time, p.Star, p.Rep);
        if (t.Time != time || t.Day != day)
        {
            t.Snooze = null;
            t.Reminded = DueAt(t) <= DateTime.Now;
        }
        Save();
    }

    public void SetDone(long id, bool done)
    {
        if (Get(id) is { } t && t.Done != done) Toggle(id);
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

    /// <summary>Quelle dei prossimi giorni, in ordine di data.</summary>
    public List<TodoItem> Later() =>
        Items.Where(t => !t.Done && IsLater(t)).OrderBy(t => t.Day, StringComparer.Ordinal).ThenBy(t => t.Time ?? "99").ToList();

    static bool IsLater(TodoItem t) => string.CompareOrdinal(t.Day, Key(Today)) > 0;

    public static DateOnly DayOf(TodoItem t) =>
        DateOnly.TryParseExact(t.Day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : Today;

    /// <summary>Quando va ricordata (tenendo conto di "tra 10 min"); null se non ha un orario.</summary>
    static DateTime? DueAt(TodoItem t)
    {
        if (!TimeOnly.TryParseExact(t.Time, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)) return null;
        var at = DayOf(t).ToDateTime(time);
        return t.Snooze is DateTime sn && sn > at ? sn : at;
    }

    /// <summary>La prima cosa il cui orario e' arrivato (anche a PC spento) e non ancora ricordata.</summary>
    public TodoItem? Due(DateTime now) =>
        Items.Where(t => !t.Done && !t.Reminded && DueAt(t) <= now).OrderBy(DueAt).FirstOrDefault();
}
