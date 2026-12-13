using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace SmartSidebar.Core;

/// <summary>File di dati in %APPDATA%\SmartSidebar: letti con un default, scritti in modo atomico.</summary>
public static class Store
{
    public static readonly string Dir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SmartSidebar");

    static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,  // accenti leggibili nel file
    };

    static Store() => Directory.CreateDirectory(Dir);

    public static string PathOf(string file) => Path.Combine(Dir, file);

    public static T Load<T>(string file) where T : new()
    {
        try
        {
            var path = PathOf(file);
            if (File.Exists(path))
                return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Json) ?? new T();
        }
        catch (Exception e) { Log($"{file}: {e.Message}"); }  // file rovinato: si riparte dal default
        return new T();
    }

    public static void Save<T>(string file, T value) => WriteText(file, JsonSerializer.Serialize(value, Json));

    public static void WriteText(string file, string text)
    {
        var path = PathOf(file);
        File.WriteAllText(path + ".tmp", text);
        File.Move(path + ".tmp", path, overwrite: true);
    }

    public static void Log(string msg)
    {
        try { File.AppendAllText(PathOf("smartsidebar.log"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {msg}\n"); }
        catch (IOException) { }
    }
}
