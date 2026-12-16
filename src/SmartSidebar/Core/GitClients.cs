using System.Diagnostics;
using System.IO;

namespace SmartSidebar.Core;

/// <summary>Programma con cui aprire i repository al posto di VS Code. Name vuoto = nessuno.</summary>
public class GitClientSettings
{
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";
    /// <summary>{repo} diventa la cartella del repository.</summary>
    public string Args { get; set; } = GitClients.Repo;
    /// <summary>Un clic su un repository apre questo invece di VS Code.</summary>
    public bool OnClick { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsSet => Name.Length > 0 && Path.Length > 0;
}

/// <param name="Places">Dove si installa di solito; un * nel nome di una cartella vale la versione piu' recente.</param>
public record GitClient(string Name, string Args, params string[] Places);

public static class GitClients
{
    public const string Repo = "\"{repo}\"";
    public const string Other = "Altro programma";

    public static readonly GitClient[] Known =
    [
        new("Fork", Repo, @"%LOCALAPPDATA%\Fork\current\Fork.exe", @"%LOCALAPPDATA%\Fork\Fork.exe"),
        new("GitKraken", "--path " + Repo, @"%LOCALAPPDATA%\gitkraken\app-*\gitkraken.exe"),
        new("Sublime Merge", Repo, @"%ProgramFiles%\Sublime Merge\sublime_merge.exe", @"%LOCALAPPDATA%\Programs\Sublime Merge\sublime_merge.exe"),
        new("SourceTree", "-f " + Repo, @"%LOCALAPPDATA%\SourceTree\SourceTree.exe", @"%ProgramFiles(x86)%\Atlassian\SourceTree\SourceTree.exe"),
        new("TortoiseGit", "/command:log /path:" + Repo, @"%ProgramFiles%\TortoiseGit\bin\TortoiseGitProc.exe"),
        new("Git Extensions", "browse " + Repo, @"%ProgramFiles%\GitExtensions\GitExtensions.exe", @"%LOCALAPPDATA%\Programs\GitExtensions\GitExtensions.exe"),
    ];

    /// <summary>Dove e' installato su questo PC; "" se non lo trova.</summary>
    public static string Find(GitClient c) => c.Places.Select(p => Find(Config.Expand(p))).FirstOrDefault(p => p.Length > 0) ?? "";

    static string Find(string place)
    {
        var dir = Path.GetDirectoryName(place) ?? "";
        if (!dir.Contains('*')) return File.Exists(place) ? place : "";
        // app-9.2.1, app-10.0.0 (Squirrel): la versione piu' alta, non l'ultima in ordine alfabetico
        var parent = Path.GetDirectoryName(dir) ?? "";
        if (!Directory.Exists(parent)) return "";
        return Directory.GetDirectories(parent, Path.GetFileName(dir))
                        .Select(d => Path.Combine(d, Path.GetFileName(place)))
                        .Where(File.Exists)
                        .OrderByDescending(p => Version.TryParse(Path.GetFileName(Path.GetDirectoryName(p)!).Split('-').Last(), out var v) ? v : new Version())
                        .FirstOrDefault() ?? "";
    }

    /// <summary>Gli argomenti con la cartella al posto di {repo}.</summary>
    public static string Arguments(string template, string repo) =>
        // un \ finale dentro le virgolette ne "scappa" la chiusura
        template.Replace("{repo}", repo.TrimEnd('\\', '/'));

    /// <summary>Apre il repository nel client scelto; false se non c'e' o non parte.</summary>
    public static bool Open(GitClientSettings c, string repo)
    {
        if (!c.IsSet) return false;
        var exe = Config.Expand(c.Path);
        // GitKraken & co. si aggiornano cambiando cartella: si ricerca il programma se quello salvato non c'e' piu'
        if (!File.Exists(exe) && Known.FirstOrDefault(k => k.Name == c.Name) is { } known) exe = Find(known);
        if (!File.Exists(exe)) { Store.Log($"{c.Name}: non trovo {c.Path}"); return false; }
        try
        {
            // dalla shell, come un doppio clic: il client non eredita niente della barra
            Process.Start(new ProcessStartInfo(exe, Arguments(c.Args, repo)) { WorkingDirectory = repo, UseShellExecute = true });
            return true;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Store.Log($"{c.Name}: {e.Message}");
            return false;
        }
    }
}
