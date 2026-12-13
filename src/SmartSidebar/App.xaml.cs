using System.Windows;
using SmartSidebar.Core;

namespace SmartSidebar;

public partial class App : Application
{
    Mutex? _single;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args.Contains("--selftest"))
        {
            try { Todos.SelfCheck(); Shutdown(0); }
            catch (Exception ex) { Store.Log(ex.Message); Shutdown(1); }
            return;
        }
        // una sola barra alla volta: due AppBar si ruberebbero lo spazio a vicenda
        _single = new Mutex(true, "SmartSidebar.SingleInstance", out var first);
        if (!first) { Shutdown(); return; }
        DispatcherUnhandledException += (_, ev) => { Store.Log("errore: " + ev.Exception); ev.Handled = true; };
        new MainWindow().Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _single?.Dispose();
        base.OnExit(e);
    }
}
