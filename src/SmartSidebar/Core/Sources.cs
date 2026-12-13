using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using Windows.Media.Control;

namespace SmartSidebar.Core;

// ---------------------------------------------------------------- PC: CPU, RAM, disco

public record SystemStats(double Cpu, double MemPct, double MemUsedGb, double MemTotGb, double DiskPct, double DiskFreeGb);

public class CpuMeter
{
    long _idle, _total;

    public double Percent()
    {
        Native.GetSystemTimes(out var idle, out var kernel, out var user);
        long total = kernel + user, di = idle - _idle, dt = total - _total;  // kernel comprende idle
        (_idle, _total) = (idle, total);
        return dt <= 0 ? 0 : Math.Clamp(100.0 * (dt - di) / dt, 0, 100);
    }

    public SystemStats Read()
    {
        var m = new Native.MEMORYSTATUSEX { Length = (uint)System.Runtime.InteropServices.Marshal.SizeOf<Native.MEMORYSTATUSEX>() };
        Native.GlobalMemoryStatusEx(ref m);
        var c = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\");
        const double Gb = 1 << 30;
        return new(Percent(), m.MemoryLoad, (m.TotalPhys - m.AvailPhys) / Gb, m.TotalPhys / Gb,
                   100.0 * (c.TotalSize - c.TotalFreeSpace) / c.TotalSize, c.TotalFreeSpace / Gb);
    }
}

// ---------------------------------------------------------------- rete: velocita' fra due letture

public record NetStats(double Down, double Up);

public class NetMeter
{
    long _rx, _tx;
    DateTime _at;

    public NetStats Read()
    {
        long rx = 0, tx = 0;
        foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
            var s = n.GetIPStatistics();
            rx += s.BytesReceived;
            tx += s.BytesSent;
        }
        var now = DateTime.UtcNow;
        var secs = Math.Max(0.5, (now - _at).TotalSeconds);
        var res = _at == default ? new NetStats(0, 0) : new NetStats(Math.Max(0, rx - _rx) / secs, Math.Max(0, tx - _tx) / secs);
        (_rx, _tx, _at) = (rx, tx, now);
        return res;
    }
}

// ---------------------------------------------------------------- servizi, porte, git

public record ServiceState(string Name, bool Up, int Port);
public record PortRow(int Port, int Pid, string Kind, string Project);
public record RepoState(string Name, string Path, string Branch, int Changes, int Ahead, int Behind);

public static class DevSources
{
    static readonly HashSet<string> DevProcs =
    [
        "python.exe", "pythonw.exe", "node.exe", "java.exe", "dotnet.exe", "php.exe", "php-cgi.exe", "ruby.exe",
        "deno.exe", "bun.exe", "uvicorn.exe", "gunicorn.exe", "daphne.exe", "flask.exe", "postgres.exe",
        "mysqld.exe", "mariadbd.exe", "redis-server.exe", "memurai.exe", "mongod.exe", "nginx.exe", "httpd.exe",
        "caddy.exe", "com.docker.backend.exe", "wslrelay.exe", "hugo.exe", "iisexpress.exe",
    ];
    static readonly string[] Kinds = ["uvicorn", "gunicorn", "daphne", "flask", "streamlit", "jupyter", "celery",
                                      "vite", "next", "webpack", "http.server"];

    public static bool TcpOpen(int port)
    {
        using var c = new TcpClient();
        try { return c.ConnectAsync("127.0.0.1", port).Wait(400) && c.Connected; }
        catch (AggregateException) { return false; }
    }

    public static List<ServiceState> Services(Config cfg) => cfg.Services.Select(s =>
    {
        var up = s.Kind == "tcp" ? s.Port > 0 && TcpOpen(s.Port)
                                 : s.Pipe.Length > 0 && File.Exists(@"\\.\pipe\" + s.Pipe);
        return new ServiceState(s.Name, up, s.Port);
    }).ToList();

    /// <summary>Nome della cartella progetto (dentro projectsRoot) citata nel percorso o nella riga di comando.</summary>
    public static string ProjectOf(IEnumerable<string?> texts, string root)
    {
        if (root.Length == 0) return "";
        var b = root.TrimEnd('\\', '/') + "\\";
        foreach (var t in texts)
        {
            var s = (t ?? "").Replace('/', '\\');
            var i = s.IndexOf(b, StringComparison.OrdinalIgnoreCase);
            if (i < 0) continue;
            var name = Regex.Split(s[(i + b.Length)..], @"[\\"" ]")[0];
            if (name.Length > 0) return name;
        }
        return "";
    }

    static string KindOf(string name, string? cmd)
    {
        var c = (cmd ?? "").ToLowerInvariant();
        if (c.Contains("manage.py") && c.Contains("runserver")) return "django";
        return Kinds.FirstOrDefault(c.Contains) ?? (name.EndsWith(".exe") ? name[..^4] : name);
    }

    /// <summary>Dev server in ascolto: processi noti, porte dei servizi o eseguiti da una cartella progetto.</summary>
    public static List<PortRow> Ports(Config cfg)
    {
        var listeners = Native.TcpListeners();
        var pids = listeners.Select(l => l.Pid).Distinct().ToList();
        var procs = new Dictionary<int, (string Name, string? Path, string? Cmd)>();
        if (pids.Count > 0)
        {
            using var s = new ManagementObjectSearcher(
                "SELECT ProcessId, Name, ExecutablePath, CommandLine FROM Win32_Process WHERE " +
                string.Join(" OR ", pids.Select(p => $"ProcessId={p}")));
            foreach (ManagementObject o in s.Get())
                procs[Convert.ToInt32(o["ProcessId"])] =
                    (((string?)o["Name"] ?? "").ToLowerInvariant(), (string?)o["ExecutablePath"], (string?)o["CommandLine"]);
        }
        var watched = cfg.Services.Where(s => s.Kind == "tcp").Select(s => s.Port).ToHashSet();
        var root = Config.Expand(cfg.ProjectsRoot);
        var rows = new List<PortRow>();
        foreach (var (port, pid) in listeners.DistinctBy(l => l.Port))
        {
            if (!procs.TryGetValue(pid, out var p)) continue;
            var proj = ProjectOf([p.Path, p.Cmd], root);
            if (!(DevProcs.Contains(p.Name) || watched.Contains(port) || proj.Length > 0)) continue;
            if (port > 49151 && !watched.Contains(port)) continue;  // porte effimere: rumore
            rows.Add(new(port, pid, KindOf(p.Name, p.Cmd), proj));
        }
        return rows.OrderBy(r => r.Port).ToList();
    }

    public static List<(string Name, string Path)> Projects(string root)
    {
        try
        {
            return Directory.EnumerateDirectories(Config.Expand(root))
                            .Select(d => (System.IO.Path.GetFileName(d), d))
                            .Where(d => !d.Item1.StartsWith('.')).OrderBy(d => d.Item1).ToList();
        }
        catch (IOException) { return []; }
        catch (UnauthorizedAccessException) { return []; }
    }

    public static List<RepoState> Git(Config cfg)
    {
        var rows = new List<RepoState>();
        foreach (var (name, path) in Projects(cfg.ProjectsRoot).Where(p => Directory.Exists(System.IO.Path.Combine(p.Path, ".git"))))
        {
            var lines = Run("git", $"-C \"{path}\" status --porcelain=v1 -b").Split('\n', StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length == 0) continue;
            var head = lines[0];
            var branch = Regex.Replace(head, @"^## (No commits yet on )?", "").Split("...")[0].Split(' ')[0];
            int Num(string word) => Regex.Match(head, word + @" (\d+)") is { Success: true } m ? int.Parse(m.Groups[1].Value) : 0;
            rows.Add(new(name, path, branch, lines.Length - 1, Num("ahead"), Num("behind")));
        }
        return rows;
    }

    static string Run(string exe, string args)
    {
        using var p = Process.Start(new ProcessStartInfo(exe, args)
        {
            RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true,
        })!;
        var output = p.StandardOutput.ReadToEndAsync();
        if (!p.WaitForExit(15000)) { p.Kill(); return ""; }
        return output.Result;
    }
}

// ---------------------------------------------------------------- meteo (Open-Meteo, nessuna chiave)

public record WeatherNow(string City, double Temp, double Wind, int Code, bool IsDay, double Max, double Min, int Rain,
                         DateTime Sunrise, DateTime Sunset);

public record Place(string Name, string Detail, double Latitude, double Longitude);

public static class Weather
{
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20), DefaultRequestHeaders = { { "User-Agent", "SmartSidebar" } } };

    static readonly Dictionary<int, string> Wmo = new()
    {
        [0] = "sereno", [1] = "poco nuvoloso", [2] = "parz. nuvoloso", [3] = "coperto", [45] = "nebbia", [48] = "nebbia",
        [51] = "pioggerella", [53] = "pioggerella", [55] = "pioggerella", [56] = "pioggerella gelata", [57] = "pioggerella gelata",
        [61] = "pioggia debole", [63] = "pioggia", [65] = "pioggia forte", [66] = "pioggia gelata", [67] = "pioggia gelata",
        [71] = "neve debole", [73] = "neve", [75] = "neve forte", [77] = "nevischio", [80] = "rovesci", [81] = "rovesci",
        [82] = "rovesci forti", [85] = "rovesci di neve", [86] = "rovesci di neve", [95] = "temporale",
        [96] = "temporale con grandine", [99] = "temporale con grandine",
    };

    public static string Describe(int code) => Wmo.GetValueOrDefault(code, "—");

    public static string Glyph(int code, bool day) => code switch
    {
        0 or 1 => day ? "\uE706" : "\uE708",
        2 => day ? "\uE9BB" : "\uE9BC",
        3 => "\uE753",
        45 or 48 => "\uE9CB",
        >= 71 and <= 77 or 85 or 86 => "\uE9C8",
        >= 95 => "\uE9C6",
        _ => "\uE9C4",
    };

    static string F(double v) => v.ToString(CultureInfo.InvariantCulture);

    public static async Task<WeatherNow?> Fetch(WeatherPlace? w)
    {
        if (w == null) return null;
        var url = $"https://api.open-meteo.com/v1/forecast?latitude={F(w.Latitude)}&longitude={F(w.Longitude)}" +
                  "&timezone=auto&forecast_days=1&current=temperature_2m,weather_code,wind_speed_10m,is_day" +
                  "&daily=temperature_2m_max,temperature_2m_min,precipitation_probability_max,sunrise,sunset";
        using var doc = JsonDocument.Parse(await Http.GetStringAsync(url));
        var cur = doc.RootElement.GetProperty("current");
        var day = doc.RootElement.GetProperty("daily");
        double D(string k) => day.GetProperty(k)[0].GetDouble();
        DateTime T(string k) => DateTime.Parse(day.GetProperty(k)[0].GetString()!, CultureInfo.InvariantCulture);
        var rain = day.GetProperty("precipitation_probability_max")[0];
        return new(w.City, cur.GetProperty("temperature_2m").GetDouble(), cur.GetProperty("wind_speed_10m").GetDouble(),
                   cur.GetProperty("weather_code").GetInt32(), cur.GetProperty("is_day").GetInt32() == 1,
                   D("temperature_2m_max"), D("temperature_2m_min"),
                   rain.ValueKind == JsonValueKind.Number ? rain.GetInt32() : 0, T("sunrise"), T("sunset"));
    }

    public static async Task<List<Place>> Search(string name)
    {
        var url = "https://geocoding-api.open-meteo.com/v1/search?count=6&language=it&format=json&name=" + Uri.EscapeDataString(name);
        using var doc = JsonDocument.Parse(await Http.GetStringAsync(url));
        if (!doc.RootElement.TryGetProperty("results", out var res)) return [];
        string S(JsonElement e, string k) => e.TryGetProperty(k, out var v) ? v.GetString() ?? "" : "";
        return res.EnumerateArray().Select(r => new Place(
            S(r, "name"), string.Join(", ", new[] { S(r, "admin1"), S(r, "country") }.Where(x => x.Length > 0)),
            r.GetProperty("latitude").GetDouble(), r.GetProperty("longitude").GetDouble())).ToList();
    }
}

// ---------------------------------------------------------------- posta: notifiche del nuovo Outlook

public class MailItem
{
    public string Id { get; set; } = "";
    public string Sender { get; set; } = "";
    public string Subject { get; set; } = "";
    public DateTime Time { get; set; }
}

public record MailFeed(List<MailItem> Items, int Today, bool Running);

/// <summary>
/// Il nuovo Outlook non si lascia leggere da altri programmi; le sue notifiche si', dal registro locale delle
/// notifiche di Windows (sola lettura). Si tengono solo mittente, oggetto e ora, in posta.json.
/// </summary>
public static class Mail
{
    public const string OutlookApp = "Microsoft.OutlookForWindows_8wekyb3d8bbwe!Microsoft.OutlookforWindows";

    static readonly string Db = Environment.ExpandEnvironmentVariables(
        @"%LOCALAPPDATA%\Microsoft\Windows\Notifications\wpndatabase.db");

    public static bool OutlookRunning() => Process.GetProcessesByName("olk").Length > 0;

    public static void OpenOutlook() => Ui.Open(@"shell:AppsFolder\" + OutlookApp);

    public static MailFeed Read()
    {
        var known = Store.Load<List<MailItem>>("posta.json").DistinctBy(m => m.Id).ToDictionary(m => m.Id);
        var changed = false;
        if (File.Exists(Db))
        {
            using var con = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = Db, Mode = SqliteOpenMode.ReadOnly, DefaultTimeout = 3,
            }.ToString());
            con.Open();
            using var cmd = con.CreateCommand();
            cmd.CommandText = "select n.Id, n.ArrivalTime, n.Payload from Notification n join NotificationHandler h " +
                              "on h.RecordId = n.HandlerId where h.PrimaryId like 'Microsoft.OutlookForWindows%' " +
                              "and n.Type = 'toast'";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var id = r.GetInt64(0).ToString(CultureInfo.InvariantCulture);
                if (known.ContainsKey(id)) continue;
                var xml = r.GetValue(2) is byte[] b ? System.Text.Encoding.UTF8.GetString(b) : r.GetValue(2)?.ToString() ?? "";
                var texts = Regex.Matches(xml, @"<text[^>]*>(.*?)</text>", RegexOptions.Singleline)
                                 .Select(m => System.Net.WebUtility.HtmlDecode(m.Groups[1].Value).Trim()).ToList();
                if (texts.Count == 0) continue;
                known[id] = new MailItem
                {
                    Id = id, Sender = texts[0], Subject = texts.Count > 1 ? texts[1] : "",
                    Time = DateTime.FromFileTimeUtc(r.GetInt64(1)).ToLocalTime(),
                };
                changed = true;
            }
        }
        var items = known.Values.OrderByDescending(m => m.Time).Take(12).ToList();
        if (changed) Store.Save("posta.json", items);
        return new(items, items.Count(m => m.Time.Date == DateTime.Today), OutlookRunning());
    }
}

// ---------------------------------------------------------------- musica: qualsiasi lettore (Spotify, browser...)

public record NowPlaying(string State, string Title, string Artist, string App, byte[]? Cover);

public static class Music
{
    static GlobalSystemMediaTransportControlsSessionManager? _mgr;

    static async Task<GlobalSystemMediaTransportControlsSession?> Session()
    {
        _mgr ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        return _mgr.GetCurrentSession();
    }

    public static async Task<NowPlaying> Read()
    {
        var s = await Session();
        if (s == null) return new("closed", "", "", "", null);
        var props = await s.TryGetMediaPropertiesAsync();
        var playing = s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
        byte[]? cover = null;
        if (props.Thumbnail != null)
        {
            try
            {
                using var stream = (await props.Thumbnail.OpenReadAsync()).AsStreamForRead();
                using var ms = new MemoryStream();
                await stream.CopyToAsync(ms);
                cover = ms.ToArray();
            }
            catch (Exception e) { Store.Log("copertina: " + e.Message); }
        }
        // "SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify" -> "SpotifyMusic", "msedge.exe" -> "msedge"
        var id = s.SourceAppUserModelId.Split('!')[0];
        var app = id.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? id[..^4] : id.Split('_')[0].Split('.')[^1];
        return new(playing ? "playing" : "paused", props.Title ?? "", props.Artist ?? "", app, cover);
    }

    public static async Task PlayPause() { if (await Session() is { } s) await s.TryTogglePlayPauseAsync(); }
    public static async Task Next() { if (await Session() is { } s) await s.TrySkipNextAsync(); }
    public static async Task Previous() { if (await Session() is { } s) await s.TrySkipPreviousAsync(); }
}
