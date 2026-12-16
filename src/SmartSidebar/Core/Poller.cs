using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace SmartSidebar.Core;

public static class Poller
{
    /// <summary>Chiede a tutte le card di rileggere i dati subito.</summary>
    public static event Action? RefreshAll;

    public static void Refresh() => RefreshAll?.Invoke();

    public static void Every<T>(FrameworkElement owner, TimeSpan interval, Func<T> fetch, Action<T> render) =>
        Every(owner, interval, () => Task.FromResult(fetch()), render);

    /// <summary>
    /// Legge i dati in background ogni <paramref name="interval"/> finche' la card e' a schermo, poi li disegna
    /// sul thread dell'interfaccia. Un errore finisce nel log e non ferma la barra.
    /// </summary>
    public static void Every<T>(FrameworkElement owner, TimeSpan interval, Func<Task<T>> fetch, Action<T> render)
    {
        var timer = new DispatcherTimer { Interval = interval };
        var busy = false;
        var lastError = "";
        async void Tick()
        {
            if (busy) return;
            busy = true;
            try { render(await Task.Run(fetch)); lastError = ""; }
            catch (Exception e)
            {
                // lo stesso errore a ogni giro (es. nessuna uscita audio) si scrive una volta sola
                if (e.Message != lastError) Store.Log($"{owner.GetType().Name}: {e.Message}");
                lastError = e.Message;
            }
            finally { busy = false; }
        }
        timer.Tick += (_, _) => Tick();
        owner.Loaded += (_, _) => { timer.Start(); RefreshAll += Tick; Tick(); };
        owner.Unloaded += (_, _) => { timer.Stop(); RefreshAll -= Tick; };
    }
}

public static class Ui
{
    public static Brush Brush(string key) => (Brush)Application.Current.Resources[key];

    /// <summary>Apre cartella, file, indirizzo o programma; gli errori finiscono nel log.</summary>
    public static void Open(string target, string kind = "url")
    {
        try
        {
            var t = Config.Expand(target);
            Process.Start(new ProcessStartInfo(t) { UseShellExecute = kind != "process" });
        }
        catch (Exception e) { Store.Log($"apri {target}: {e.Message}"); }
    }

    /// <summary>Come Open, ma senza espandere %...%: negli indirizzi e' una codifica, non una variabile.</summary>
    public static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception e) { Store.Log($"apri indirizzo: {e.Message}"); }
    }

    public static void OpenProject(string path)
    {
        var code = Config.Expand(Config.Current.VsCode);
        if (System.IO.File.Exists(code))
            try { Process.Start(code, $"\"{path}\""); return; }
            catch (Exception e) { Store.Log($"VS Code: {e.Message}"); }
        Open(path, "folder");
    }

    /// <summary>Il repository nel client Git scelto nelle impostazioni; se non c'e', come <see cref="OpenProject"/>.</summary>
    public static void OpenInGitClient(string path)
    {
        if (!GitClients.Open(Config.Current.GitClient, path)) OpenProject(path);
    }

    /// <summary>Clic su un repository: VS Code o il client Git, come scelto nelle impostazioni.</summary>
    public static void OpenRepo(string path)
    {
        if (Config.Current.GitClient.OnClick) OpenInGitClient(path);
        else OpenProject(path);
    }

    public static string Ago(DateTime when)
    {
        var mins = (int)(DateTime.Now - when).TotalMinutes;
        return mins < 1 ? "adesso" : mins < 60 ? $"{mins} min fa"
             : when.Date == DateTime.Today ? when.ToString("HH:mm") : when.ToString("dd/MM");
    }

    public static string Rate(double bytesPerSec)
    {
        string[] units = ["B/s", "KB/s", "MB/s", "GB/s"];
        var i = 0;
        while (bytesPerSec >= 1000 && i < units.Length - 1) { bytesPerSec /= 1024; i++; }
        return i == 0 || bytesPerSec >= 10 ? $"{bytesPerSec:0} {units[i]}" : $"{bytesPerSec:0.0} {units[i]}";
    }

    /// <summary>Linea dell'andamento recente: i valori riempiono tutta la larghezza, il massimo tocca il bordo alto.</summary>
    public static void Spark(System.Windows.Shapes.Polyline line, IReadOnlyList<double> values, double max, int slots)
    {
        double w = Math.Max(1, ((FrameworkElement)line.Parent).ActualWidth), h = line.Height;
        var pts = new PointCollection();
        for (var i = 0; i < values.Count; i++)
            pts.Add(new Point(w * (slots - values.Count + i) / Math.Max(1, slots - 1),
                              h - 1 - (h - 2) * Math.Clamp(values[i] / Math.Max(max, 1e-9), 0, 1)));
        line.Points = pts;
    }

    public static string Liters(int ml) => $"{ml / 1000.0:0.##} L";

    /// <summary>Colore stabile per un nome (avatar posta, pallini git).</summary>
    public static Brush ColorFor(string name)
    {
        string[] keys = ["Sky", "Lilac", "Rose", "Mint", "Peach", "Butter", "Coral"];
        return Brush(keys[name.Sum(c => c) % keys.Length]);
    }
}
