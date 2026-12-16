using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace SmartSidebar.Core;

/// <summary>
/// File di dati in %APPDATA%\SmartSidebar (o nella cartella indicata da SMARTSIDEBAR_DATA, usata dai test).
/// Scritti in modo atomico tenendo la versione precedente in .bak; un file illeggibile non viene mai sovrascritto
/// senza prima metterne da parte una copia.
/// </summary>
public static class Store
{
    const long MaxLog = 512 * 1024;

    public static readonly string Dir = Environment.GetEnvironmentVariable("SMARTSIDEBAR_DATA") is { Length: > 0 } d
        ? d : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SmartSidebar");

    static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,  // accenti leggibili nel file
    };

    static readonly object Gate = new(), LogGate = new();
    static readonly HashSet<string> Unreadable = [];

    static Store() => Directory.CreateDirectory(Dir);

    public static string PathOf(string file) => Path.Combine(Dir, file);

    /// <summary>Il file, altrimenti la copia precedente (.bak), altrimenti il default.</summary>
    public static T Load<T>(string file) where T : new()
    {
        lock (Gate)
        {
            var path = PathOf(file);
            if (File.Exists(path))
            {
                if (TryRead(path, out T? value)) return value!;
                Unreadable.Add(file);
            }
            if (File.Exists(path + ".bak") && TryRead(path + ".bak", out T? old))
            {
                Log($"{file}: uso la copia precedente");
                return old!;
            }
            return new T();
        }
    }

    static bool TryRead<T>(string path, out T? value)
    {
        value = default;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                value = JsonSerializer.Deserialize<T>(File.ReadAllText(path), Json);
                return value != null;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException && attempt < 5)
            {
                Thread.Sleep(50);  // antivirus o backup che lo tengono aperto: di solito e' questione di attimi
            }
            catch (Exception e)
            {
                Log($"{Path.GetFileName(path)}: {e.Message}");
                return false;
            }
        }
    }

    public static void Save<T>(string file, T value) => WriteText(file, JsonSerializer.Serialize(value, Json));

    public static void WriteText(string file, string text)
    {
        lock (Gate)
        {
            string path = PathOf(file), tmp = path + ".tmp";
            using (var f = new FileStream(tmp, FileMode.Create, FileAccess.Write))
            {
                f.Write(System.Text.Encoding.UTF8.GetBytes(text));
                f.Flush(flushToDisk: true);
            }
            if (!File.Exists(path)) { File.Move(tmp, path); return; }
            if (Unreadable.Contains(file))
            {
                // niente .bak: quello buono resta li', il file rovinato va da parte
                File.Move(path, $"{path}.rovinato-{DateTime.Now:yyyyMMdd-HHmmss}", overwrite: true);
                File.Move(tmp, path);
                Unreadable.Remove(file);
            }
            else File.Replace(tmp, path, path + ".bak", ignoreMetadataErrors: true);
        }
    }

    public static void Delete(string file)
    {
        try { File.Delete(PathOf(file)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log($"{file}: {e.Message}"); }
    }

    public static void Log(string msg)
    {
        lock (LogGate)
        {
            try
            {
                var path = PathOf("smartsidebar.log");
                if (new FileInfo(path) is { Exists: true, Length: > MaxLog }) File.Move(path, path + ".old", overwrite: true);
                File.AppendAllText(path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {msg}\n");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }
}
