using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SmartSidebar.Core;

public class ClaudeSettings
{
    /// <summary>Avvisa quando Claude fa una domanda o chiede un permesso.</summary>
    public bool AlertWaiting { get; set; } = true;
    /// <summary>Avvisa quando finisce un lavoro.</summary>
    public bool AlertDone { get; set; } = true;
    public bool Sound { get; set; } = true;
    /// <summary>Anima la card finche' Claude aspetta una risposta.</summary>
    public bool Animate { get; set; } = true;
    /// <summary>Per quanto le sessioni in cui Claude ha finito restano nella card (minuti).</summary>
    public int DoneMinutes { get; set; } = 60;
}

/// <summary>Working: sta lavorando. Waiting: fermo su una domanda o un permesso. Done: ha finito, tocca a te.</summary>
public enum ClaudeState { Working, Waiting, Done }

/// <param name="AppId">Id nell'app desktop, per aprirla con un clic; vuoto se la sessione sta in un terminale.</param>
/// <param name="Ask">Cosa sta chiedendo, quando si sa.</param>
public record ClaudeSession(string Id, string Name, string Project, ClaudeState State, DateTime Since, string AppId, string Ask = "");

/// <summary>Una domanda scritta in chat a fine turno e rimasta senza risposta: il pallino arancione nell'elenco dell'app.</summary>
public record ClaudeAsk(string AppId, string Id, string Title, string Project, DateTime At, string Text);

/// <summary>
/// Sessioni di Claude Code aperte su questo PC (app desktop, terminale, editor), dai file che Claude tiene in
/// ~/.claude/sessions: uno per processo, con nome e stato. Le domande rimaste aperte in chat, anche in sessioni chiuse, le sa
/// invece solo l'app desktop, nei suoi file. Sola lettura. E' un formato interno di Claude, non
/// documentato: quello che non si riconosce viene ignorato.
/// </summary>
public static class Claude
{
    static readonly string Root = Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR") is { Length: > 0 } d
        ? d : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude");

    public static (List<ClaudeSession> Sessions, bool InFront) Read() =>
        (Merge(Read(Path.Combine(Root, "sessions"), IsAlive), Asks(AppFolders()), DateTime.Now), AppInFront());

    public static List<ClaudeSession> Read(string folder, Func<int, long, bool> alive)
    {
        var list = new List<ClaudeSession>();
        if (!Directory.Exists(folder)) return list;
        foreach (var file in Directory.EnumerateFiles(folder, "*.json"))
        {
            try
            {
                using var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var doc = JsonDocument.Parse(f);
                if (Parse(doc.RootElement, alive) is { } s) list.Add(s);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { }  // lo sta riscrivendo: al prossimo giro
        }
        return Sort(list);
    }

    // prima chi aspetta, poi chi ha finito da meno tempo
    static List<ClaudeSession> Sort(IEnumerable<ClaudeSession> list) =>
        list.OrderBy(s => s.State switch { ClaudeState.Waiting => 0, ClaudeState.Done => 1, _ => 2 }).ThenByDescending(s => s.Since).ToList();

    /// <summary>Una sessione ferma con una domanda aperta non ha finito: aspetta. Se sta lavorando, la risposta c'e' gia' stata.</summary>
    public static List<ClaudeSession> Merge(List<ClaudeSession> running, IEnumerable<ClaudeAsk> asks, DateTime now)
    {
        var all = running.ToList();
        foreach (var a in asks.Where(a => now - a.At < TimeSpan.FromDays(7)))  // dopo una settimana anche l'app la lascia perdere
        {
            var i = all.FindIndex(s => s.AppId == a.AppId);
            if (i < 0) all.Add(new(a.Id, a.Title, a.Project, ClaudeState.Waiting, a.At, a.AppId, a.Text));
            else if (all[i].State == ClaudeState.Done) all[i] = all[i] with { State = ClaudeState.Waiting, Since = a.At, Ask = a.Text };
        }
        return Sort(all);
    }

    static IEnumerable<string> AppFolders()
    {
        var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Claude-Data");
        var roots = Directory.Exists(data) ? Directory.GetDirectories(data, "claude_*").ToList() : [];
        roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Claude"));  // versioni meno recenti
        return roots.Select(r => Path.Combine(r, "claude-code-sessions")).Where(Directory.Exists);
    }

    // un file per chat, anche vecchie: si rilegge solo quello che e' cambiato
    static readonly Dictionary<string, (DateTime Written, ClaudeAsk? Ask)> Known = [];

    public static List<ClaudeAsk> Asks(IEnumerable<string> folders)
    {
        var list = new List<ClaudeAsk>();
        lock (Known)
            foreach (var file in folders.SelectMany(f => new DirectoryInfo(f).EnumerateFiles("local_*.json", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 2 })))
            {
                if (!Known.TryGetValue(file.FullName, out var k) || k.Written != file.LastWriteTimeUtc)
                    try
                    {
                        using var f = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                        using var doc = JsonDocument.Parse(f);
                        Known[file.FullName] = k = (file.LastWriteTimeUtc, ParseAsk(doc.RootElement));
                    }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { }  // al prossimo giro
                if (k.Ask != null) list.Add(k.Ask);
            }
        return list;
    }

    static ClaudeAsk? ParseAsk(JsonElement e)
    {
        static JsonElement? Get(JsonElement? o, string k) => o is { ValueKind: JsonValueKind.Object } x && x.TryGetProperty(k, out var v) ? v : null;
        static string Str(JsonElement? v) => v is { ValueKind: JsonValueKind.String } s ? s.GetString()! : "";
        if (Get(e, "isArchived") is { ValueKind: JsonValueKind.True } || Get(Get(e, "standingAsk"), "at") is not { ValueKind: JsonValueKind.Number } at) return null;
        var id = Str(Get(e, "sessionId"));
        if (!IsId(id) || !at.TryGetInt64(out var ms) || ms is <= 0 or >= MaxMs) return null;
        var cli = Str(Get(e, "cliSessionId"));
        var title = Str(Get(e, "title"));
        return new(id, cli.Length > 0 ? cli : id, title.Length > 0 ? title : "Sessione", Path.GetFileName(Str(Get(e, "cwd")).TrimEnd('\\', '/')),
                   DateTimeOffset.FromUnixTimeMilliseconds(ms).LocalDateTime, Str(Get(Get(e, "postTurnSummary"), "needs_action")).Trim());
    }

    const long MaxMs = 253402300800000;  // oltre l'anno 9999 le date non esistono
    static bool IsId(string s) => Regex.IsMatch(s, "^[A-Za-z0-9_-]+$");

    static ClaudeSession? Parse(JsonElement e, Func<int, long, bool> alive)
    {
        if (e.ValueKind != JsonValueKind.Object) return null;
        string Str(string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
        long Num(string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var n) ? n : 0;

        ClaudeState? state = Str("status") switch { "busy" => ClaudeState.Working, "waiting" => ClaudeState.Waiting, "idle" => ClaudeState.Done, _ => null };
        var id = Str("sessionId");
        if (state == null || id.Length == 0) return null;
        _ = long.TryParse(Str("procStart"), out var started);
        if (!alive((int)Num("pid"), started)) return null;  // chiusa male: il file e' rimasto li'

        var project = Path.GetFileName(Str("cwd").TrimEnd('\\', '/'));
        var name = Str("name");
        var app = Str("entrypoint") == "claude-desktop" ? Str("hostSessionId") : "";
        var since = Num("statusUpdatedAt") is > 0 and < MaxMs and var ms ? DateTimeOffset.FromUnixTimeMilliseconds(ms).LocalDateTime : DateTime.Now;
        return new(id, name.Length > 0 ? name : project.Length > 0 ? project : "Sessione", project, state.Value, since,
                   IsId(app) ? app : "");
    }

    static bool IsAlive(int pid, long started)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            // stesso numero ma processo diverso: Windows li riusa
            return started == 0 || Math.Abs((p.StartTime.ToUniversalTime() - DateTime.FromFileTimeUtc(started)).TotalSeconds) < 5;
        }
        catch (ArgumentException) { return false; }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { return true; }  // vivo, ma non si lascia leggere
    }

    static bool AppInFront()
    {
        GetWindowThreadProcessId(GetForegroundWindow(), out var pid);
        try { using var p = Process.GetProcessById((int)pid); return p.ProcessName.Equals("claude", StringComparison.OrdinalIgnoreCase); }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException) { return false; }
    }

    /// <summary>Apre la sessione nell'app desktop.</summary>
    public static void Open(ClaudeSession s)
    {
        if (s.AppId.Length > 0)
            Ui.OpenUrl($"claude://code/{(s.State == ClaudeState.Waiting ? "needs-input" : "continue")}?session={s.AppId}");
    }

    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
}

/// <summary>Decide quando avvisare, confrontando ogni lettura con quella prima.</summary>
public class ClaudeWatch
{
    // una sessione puo' fermarsi per un attimo e ripartire da sola: si avvisa solo se resta ferma
    static readonly TimeSpan Settle = TimeSpan.FromSeconds(5);

    // passata un'ora chi doveva accorgersene se n'e' accorto: resta la card, senza animazioni ne' avvisi a ogni avvio
    static readonly TimeSpan Fresh = TimeSpan.FromHours(1);

    /// <summary>C'e' una domanda o un permesso recente, e non lo si sta gia' guardando?</summary>
    public static bool NeedsAnswer(IEnumerable<ClaudeSession> list, bool appInFront, DateTime now) =>
        list.Any(s => s.State == ClaudeState.Waiting && now - s.Since >= Settle && now - s.Since < Fresh && !(appInFront && s.AppId.Length > 0));

    class Track { public ClaudeState State; public DateTime At; public bool Handled; }

    readonly Dictionary<string, Track> _seen = [];
    bool _first = true;

    /// <summary>Da avvisare adesso, e gli id delle sessioni il cui avviso non serve piu'.</summary>
    public (List<ClaudeSession> Alert, List<string> Clear) Update(IReadOnlyList<ClaudeSession> now, bool appInFront, DateTime time)
    {
        var alert = new List<ClaudeSession>();
        var clear = _seen.Keys.Except(now.Select(s => s.Id)).ToList();
        foreach (var id in clear) _seen.Remove(id);
        foreach (var s in now)
        {
            if (!_seen.TryGetValue(s.Id, out var t) || t.State != s.State)
            {
                // gia' finite o in attesa da tanto all'avvio della barra, o appena aperte e ancora vuote: niente avviso
                var old = t == null && (s.State == ClaudeState.Done || time - s.Since >= Fresh);
                if (t != null) clear.Add(s.Id);
                _seen[s.Id] = t = new Track { State = s.State, At = _first ? time - Settle : time, Handled = old || s.State == ClaudeState.Working };
            }
            if (t.Handled) continue;
            if (appInFront && s.AppId.Length > 0)
            {
                // sta gia' guardando Claude: il lavoro finito lo vede li', una domanda resta da ricordare se se ne va
                if (s.State == ClaudeState.Done) t.Handled = true;
                continue;
            }
            if (time - t.At < Settle) continue;
            t.Handled = true;
            alert.Add(s);
        }
        _first = false;
        return (alert, clear);
    }
}
