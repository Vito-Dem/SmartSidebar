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
}

/// <summary>Working: sta lavorando. Waiting: fermo su una domanda o un permesso. Done: ha finito, tocca a te.</summary>
public enum ClaudeState { Working, Waiting, Done }

/// <param name="AppId">Id nell'app desktop, per aprirla con un clic; vuoto se la sessione sta in un terminale.</param>
public record ClaudeSession(string Id, string Name, string Project, ClaudeState State, DateTime Since, string AppId);

/// <summary>
/// Sessioni di Claude Code aperte su questo PC (app desktop, terminale, editor), dai file che Claude tiene in
/// ~/.claude/sessions: uno per processo, con nome e stato. Sola lettura. E' un formato interno di Claude, non
/// documentato: quello che non si riconosce viene ignorato.
/// </summary>
public static class Claude
{
    static readonly string Root = Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR") is { Length: > 0 } d
        ? d : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude");

    public static (List<ClaudeSession> Sessions, bool InFront) Read() => (Read(Path.Combine(Root, "sessions"), IsAlive), AppInFront());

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
        // prima chi aspetta, poi chi ha finito da meno tempo
        return list.OrderBy(s => s.State switch { ClaudeState.Waiting => 0, ClaudeState.Done => 1, _ => 2 }).ThenByDescending(s => s.Since).ToList();
    }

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
        var since = Num("statusUpdatedAt") is > 0 and < 253402300800000 and var ms ? DateTimeOffset.FromUnixTimeMilliseconds(ms).LocalDateTime : DateTime.Now;
        return new(id, name.Length > 0 ? name : project.Length > 0 ? project : "Sessione", project, state.Value, since,
                   Regex.IsMatch(app, "^[A-Za-z0-9_-]+$") ? app : "");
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
                // sessioni gia' finite all'avvio della barra, o appena aperte e ancora vuote: niente avviso
                var old = t == null && s.State == ClaudeState.Done;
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
