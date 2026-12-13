using System.IO;
using System.Windows.Controls;
using System.Windows.Threading;
using SmartSidebar.Core;

namespace SmartSidebar.Cards;

/// <summary>Blocco note che si salva da solo in appunti.txt, poco dopo l'ultima modifica.</summary>
public partial class NotesCard : CardBase
{
    public const string File = "appunti.txt";
    readonly DispatcherTimer _save = new() { Interval = TimeSpan.FromMilliseconds(800) };
    readonly DispatcherTimer _clear = new() { Interval = TimeSpan.FromSeconds(1.5) };
    bool _loading = true;

    public NotesCard()
    {
        InitializeComponent();
        var path = Store.PathOf(File);
        Text.Text = System.IO.File.Exists(path) ? System.IO.File.ReadAllText(path) : "";
        _loading = false;
        _save.Tick += (_, _) => Save();
        _clear.Tick += (_, _) => { _clear.Stop(); Extra = ""; };
        Unloaded += (_, _) => Shutdown();
    }

    public override void Shutdown()
    {
        if (_save.IsEnabled) Save();  // non perdere l'ultima modifica
    }

    void Text_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_loading) return;
        _save.Stop();
        _save.Start();
    }

    void Save()
    {
        _save.Stop();
        try
        {
            Store.WriteText(File, Text.Text);
            Extra = "salvato";
            _clear.Start();
        }
        catch (IOException ex) { Extra = "non salvato"; Store.Log("appunti: " + ex.Message); }
    }
}
