using System.Windows;
using SmartSidebar.Core;

namespace SmartSidebar;

public partial class App : Application
{
    Mutex? _single;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // una sola barra alla volta: due AppBar si ruberebbero lo spazio a vicenda (una di prova, con altri dati, puo' stare accanto)
        var test = Environment.GetEnvironmentVariable("SMARTSIDEBAR_DATA") is { Length: > 0 };
        _single = new Mutex(true, "SmartSidebar.SingleInstance" + (test ? ".Prova" : ""), out var first);
        if (!first) { Shutdown(); return; }
        Store.Delete("posta.json");  // mittenti e oggetti salvati in chiaro dalle versioni che leggevano Outlook
        DispatcherUnhandledException += (_, ev) => { Store.Log("errore: " + ev.Exception); ev.Handled = true; };
        // se la barra non parte, meglio dirlo e uscire che restare un processo invisibile che blocca i prossimi avvii
        try { new MainWindow().Show(); }
        catch (Exception ex)
        {
            Store.Log("avvio: " + ex);
            MessageBox.Show($"SmartSidebar non riesce a partire:\n{ex.Message}\n\nDettagli in {Store.PathOf("smartsidebar.log")}", "SmartSidebar");
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _single?.Dispose();
        base.OnExit(e);
    }
}
