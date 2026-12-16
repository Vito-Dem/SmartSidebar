using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace SmartSidebar.Core;

/// <param name="Sha256">Impronta che GitHub calcola per lo zip; vuota nelle release piu' vecchie che non ce l'hanno.</param>
public record Release(Version Version, string Url, string Sha256);

/// <summary>
/// Nuove versioni dalle release di GitHub. La barra controlla ogni tanto, mostra un pallino e si aggiorna solo quando
/// lo chiedi: scarica lo zip, ne controlla l'impronta, lo estrae e lascia a uno script il compito di copiare i file
/// appena la barra si chiude e di riavviarla.
/// </summary>
public static class Updater
{
    public const string Repo = "Vito-Dem/SmartSidebar";
    public const string Asset = "SmartSidebar-win-x64.zip";
    const string Exe = "SmartSidebar.exe";

    static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromMinutes(5),
        DefaultRequestHeaders = { { "User-Agent", "SmartSidebar" }, { "Accept", "application/vnd.github+json" } },
    };

    public static Version Current { get; } = Normalize(Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0));

    /// <summary>Dove sta il programma. Da una cartella di compilazione (dotnet run) non ci si aggiorna.</summary>
    static string Folder => AppContext.BaseDirectory;

    public static bool CanUpdate =>
        !Folder.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
        && File.Exists(Path.Combine(Folder, Exe));

    // 1.2 e 1.2.0 sono la stessa versione; la quarta cifra non si usa
    static Version Normalize(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build));

    /// <summary>L'ultima release, se e' piu' nuova di questa; null se non c'e' niente di nuovo (o niente di valido).</summary>
    public static async Task<Release?> Check()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var r = await Http.GetAsync($"https://api.github.com/repos/{Repo}/releases/latest", cts.Token);
        if (r.StatusCode == System.Net.HttpStatusCode.NotFound) return null;  // ancora nessuna release
        r.EnsureSuccessStatusCode();
        var rel = Parse(await r.Content.ReadAsStringAsync(cts.Token));
        return rel != null && rel.Version > Current ? rel : null;
    }

    /// <summary>La release com'e' descritta dalle API di GitHub; null se manca lo zip o il numero di versione.</summary>
    public static Release? Parse(string json)
    {
        try
        {
            var e = JsonDocument.Parse(json).RootElement;
            if (e.TryGetProperty("draft", out var d) && d.ValueKind == JsonValueKind.True) return null;
            if (e.TryGetProperty("prerelease", out var p) && p.ValueKind == JsonValueKind.True) return null;
            var tag = e.GetProperty("tag_name").GetString() ?? "";
            if (!Version.TryParse(tag.TrimStart('v', 'V'), out var version)) return null;
            foreach (var a in e.GetProperty("assets").EnumerateArray())
            {
                if (a.GetProperty("name").GetString() != Asset) continue;
                var url = a.GetProperty("browser_download_url").GetString() ?? "";
                // solo dalle release di questo repository, mai da un indirizzo qualsiasi
                if (!url.StartsWith($"https://github.com/{Repo}/releases/download/", StringComparison.Ordinal)) return null;
                var digest = a.TryGetProperty("digest", out var g) && g.GetString() is { } s && s.StartsWith("sha256:") ? s[7..].ToLowerInvariant() : "";
                return new Release(Normalize(version), url, digest);
            }
            return null;
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException) { return null; }
    }

    /// <summary>
    /// Scarica, controlla ed estrae la nuova versione, poi avvia lo script che la installa quando questo processo esce.
    /// Torna l'errore da mostrare, o null: allora la barra deve chiudersi.
    /// </summary>
    public static async Task<string?> Prepare(Release rel)
    {
        if (!CanUpdate) return "Questa è una versione di sviluppo: si aggiorna con installa.ps1.";
        var work = Path.Combine(Path.GetTempPath(), "SmartSidebar-aggiornamento", Guid.NewGuid().ToString("N"));
        string? error;
        try { error = await Prepare(rel, work); }
        catch (Exception ex) when (ex is IOException or HttpRequestException or TaskCanceledException or UnauthorizedAccessException
                                         or InvalidDataException or System.ComponentModel.Win32Exception)
        {
            Store.Log("aggiornamento: " + ex.Message);
            error = ex is HttpRequestException or TaskCanceledException ? "Download non riuscito: serve la connessione." : "Non riesco a preparare l'aggiornamento: " + ex.Message;
        }
        // andato bene: la cartella la toglie lo script, dopo aver copiato i file
        if (error != null)
            try { Directory.Delete(work, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return error;
    }

    static async Task<string?> Prepare(Release rel, string work)
    {
        Directory.CreateDirectory(work);
        var zip = Path.Combine(work, Asset);
        await using (var file = File.Create(zip))
        await using (var net = await Http.GetStreamAsync(rel.Url))
            await net.CopyToAsync(file);
        if (rel.Sha256.Length > 0)
        {
            await using var f = File.OpenRead(zip);
            if (Convert.ToHexStringLower(await SHA256.HashDataAsync(f)) != rel.Sha256)
                return "Il file scaricato non corrisponde a quello della release: non lo installo.";
        }
        var files = Path.Combine(work, "file");
        ZipFile.ExtractToDirectory(zip, files);
        if (!File.Exists(Path.Combine(files, Exe))) return "Lo zip della release non contiene SmartSidebar.exe.";

        var script = Path.Combine(work, "installa.ps1");
        File.WriteAllText(script, Script);
        var start = new ProcessStartInfo("powershell.exe") { UseShellExecute = false, CreateNoWindow = true };
        foreach (var a in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-WindowStyle", "Hidden", "-File", script,
                                  "-Aspetta", Environment.ProcessId.ToString(), "-Da", files, "-A", Folder.TrimEnd('\\'),
                                  "-Log", Store.PathOf("smartsidebar.log") })
            start.ArgumentList.Add(a);
        Process.Start(start);
        return null;
    }

    // aspetta che la barra si chiuda, copia i file nuovi sopra i vecchi e la riavvia (anche se la copia non riesce)
    const string Script = """
        param([int]$Aspetta, [string]$Da, [string]$A, [string]$Log)
        Wait-Process -Id $Aspetta -Timeout 60 -ErrorAction SilentlyContinue
        for ($i = 1; ; $i++) {
            try { Copy-Item -Path (Join-Path $Da '*') -Destination $A -Recurse -Force -ErrorAction Stop; break }
            catch {
                if ($i -ge 20) { Add-Content -Path $Log -Value ("{0:yyyy-MM-dd HH:mm:ss} aggiornamento: {1}" -f (Get-Date), $_); break }
                Start-Sleep -Milliseconds 500
            }
        }
        Start-Process -FilePath (Join-Path $A 'SmartSidebar.exe') -WorkingDirectory $A
        Remove-Item -Path (Split-Path $Da) -Recurse -Force -ErrorAction SilentlyContinue
        """;
}
