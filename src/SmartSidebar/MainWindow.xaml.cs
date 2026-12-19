using System.Net.Http;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using SmartSidebar.Cards;
using SmartSidebar.Core;
using SmartSidebar.Settings;

namespace SmartSidebar;

/// <summary>Barra agganciata a un bordo dello schermo scelto (AppBar di Windows): le altre finestre non la coprono.</summary>
public partial class MainWindow : Window
{
    const int HotkeyToggle = 1, HotkeyPalette = 2, WM_HOTKEY = 0x0312, WM_DISPLAYCHANGE = 0x007E, ABE_LEFT = 0, ABE_RIGHT = 2, ABN_POSCHANGED = 1, ABN_FULLSCREENAPP = 2;
    const uint ABM_NEW = 0, ABM_REMOVE = 1, ABM_QUERYPOS = 2, ABM_SETPOS = 3;
    const uint SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10, SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2;
    static readonly IntPtr HWND_BOTTOM = 1;

    readonly int _appBarMsg = RegisterWindowMessage("SmartSidebar.AppBar");
    readonly int _taskbarCreated = RegisterWindowMessage("TaskbarCreated");
    readonly List<CardBase> _cards = [];
    IntPtr _hwnd;
    bool _docked, _shown;
    PaletteWindow? _palette;
    SettingsWindow? _settings;
    Release? _update;
    bool _updating, _foundByHand;

    public MainWindow()
    {
        InitializeComponent();
        Slide.X = HiddenX;
        ContentRendered += (_, _) =>
        {
            Animate(true);
            if (Config.Current.FirstRun) Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => OpenSettings());
        };
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) => UpdateClock();
        timer.Start();
        UpdateClock();
        BuildCards();
        // la prima volta poco dopo l'avvio, senza rallentarlo; poi ogni 6 ore
        var updates = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        updates.Tick += (_, _) => { updates.Interval = TimeSpan.FromHours(6); CheckUpdate(); };
        updates.Start();
        // le caselle di testo col cursore chiedono di restare visibili a ogni aggiornamento e riportano
        // lo scroll su di se': lo scroll lo decide solo chi usa la rotellina
        CardHost.RequestBringIntoView += (_, e) => e.Handled = true;
    }

    void UpdateClock()
    {
        var now = DateTime.Now;
        var hello = now.Hour switch { >= 5 and < 12 => "Buongiorno", >= 12 and < 18 => "Buon pomeriggio", >= 18 and < 23 => "Buonasera", _ => "Buonanotte" };
        var name = Config.Current.UserName;
        Greeting.Text = name.Length > 0 ? $"{hello}, {name} ✿" : $"{hello} ✿";
        TimeText.Text = now.ToString("HH:mm");
        DateText.Text = now.ToString("dddd d MMMM");
    }

    // ---- card

    static CardBase? Create(string id) => id switch
    {
        "calendario" => new CalendarCard(),
        "dafare" => new TodoCard(),
        "meteo" => new WeatherCard(),
        "acqua" => new WaterCard(),
        "schermo" => new ScreenCard(),
        "musica" => new MusicCard(),
        "posta" => new MailCard(),
        "claude" => new ClaudeCard(),
        "focus" => new FocusCard(),
        "pc" => new PcCard(),
        "rete" => new NetCard(),
        "servizi" => new ServicesCard(),
        "porte" => new PortsCard(),
        "git" => new GitCard(),
        "appunti" => new NotesCard(),
        "azioni" => new ActionsCard(),
        _ => null,
    };

    void BuildCards()
    {
        foreach (var c in _cards) c.Shutdown();
        _cards.Clear();
        CardHost.Children.Clear();
        foreach (var s in Config.Current.CardLayout().Where(s => s.Show))
        {
            if (Create(s.Id) is not { } card) continue;
            _cards.Add(card);
            CardHost.Children.Add(card.Wrap(Config.AllCards.First(a => a.Id == s.Id), s.OnlyWhenUseful));
        }
    }

    T? Card<T>() where T : CardBase => _cards.OfType<T>().FirstOrDefault();

    public void OpenSettings(string page = "generale")
    {
        // dai comandi veloci si puo' chiedere anche quando e' gia' aperta
        if (_settings != null) { _settings.Activate(); _settings.Select(page); return; }
        // sospese: cosi' si possono ripremere nelle impostazioni per sceglierle di nuovo
        UnregisterHotkeys();
        var (screen, right) = (Config.Current.Screen, Config.Current.RightSide);
        var saved = false;
        try
        {
            _settings = new SettingsWindow(page) { Owner = this };
            saved = _settings.ShowDialog() == true;
        }
        finally
        {
            _settings = null;
            RegisterHotkeys();
        }
        if (!saved) return;
        // altro schermo o altro bordo: basta chiedere il posto nuovo, Windows libera da solo quello vecchio
        if (_docked && (Config.Current.Screen, Config.Current.RightSide) != (screen, right)) Reposition();
        Mail.Reset();
        BuildCards();
        UpdateClock();
        CheckUpdate();
    }

    // ---- aggiornamenti

    async void CheckUpdate()
    {
        if (_updating) return;
        if (!Updater.CanUpdate) { ShowUpdate(null); return; }
        // controllo automatico spento: resta solo quello che si e' cercato a mano dalle impostazioni
        if (!Config.Current.CheckUpdates) { if (!_foundByHand) ShowUpdate(null); return; }
        try { ShowUpdate(await Updater.Check()); }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { }  // senza rete: si riprova al prossimo giro
        catch (Exception e) { Store.Log("controllo aggiornamenti: " + e.Message); }
    }

    /// <summary>Trovato con «Cerca aggiornamenti»: il pallino compare subito, anche col controllo automatico spento.</summary>
    public void Found(Release r)
    {
        _foundByHand = true;
        ShowUpdate(r);
    }

    void ShowUpdate(Release? r)
    {
        _update = r;
        UpdateDot.Visibility = _update != null ? Visibility.Visible : Visibility.Collapsed;
        UpdateDot.ToolTip = _update != null ? $"C'è SmartSidebar {_update.Version}: clic per aggiornare" : null;
    }

    void Update_Click(object sender, RoutedEventArgs e)
    {
        if (_update is not { } r || _updating) return;
        Toast.Show("aggiornamento", $"SmartSidebar {r.Version}", $"Ora hai la {Updater.Current}. Aggiornando la barra si chiude e riparte da sola.",
                   "Mint", ("Aggiorna", () => Install(r)), ("Più tardi", () => { }));
    }

    async void Install(Release r)
    {
        _updating = true;
        UpdateDot.IsEnabled = false;
        UpdateDot.ToolTip = "Scarico l'aggiornamento…";
        var error = await Updater.Prepare(r);
        if (error == null) { Exit(); return; }
        _updating = false;
        UpdateDot.IsEnabled = true;
        ShowUpdate(r);
        Toast.Show("aggiornamento", "Aggiornamento non riuscito", error, "Coral");
    }

    // ---- comandi veloci

    List<PaletteItem> PaletteItems()
    {
        var cfg = Config.Current;
        var items = new List<PaletteItem>();
        var projects = DevSources.Projects(cfg.ProjectsRoot);
        items.AddRange(projects.Select(p => new PaletteItem($"apri {p.Name}", "progetto in VS Code", () => Ui.OpenProject(p.Path))));
        items.AddRange(projects.Select(p => new PaletteItem($"cartella {p.Name}", "Esplora file", () => Ui.Open(p.Path, "folder"))));
        if (cfg.GitClient.IsSet)
            items.AddRange(projects.Select(p => new PaletteItem($"git {p.Name}", "in " + cfg.GitClient.Name, () => Ui.OpenInGitClient(p.Path))));
        items.AddRange(cfg.Actions.Select(a => new PaletteItem(a.Label, "azione", () => Ui.Open(a.Target, a.Kind))));
        void Add(string title, string sub, Action run) => items.Add(new(title, sub, run));
        Add("musica play / pausa", "lettore attivo", () => _ = Music.PlayPause());
        Add("musica brano successivo", "lettore attivo", () => _ = Music.Next());
        Add("musica brano precedente", "lettore attivo", () => _ = Music.Previous());
        items.AddRange(cfg.Mail.Accounts.Where(a => Mail.IsWebUrl(a.WebUrl)).Select(a => new PaletteItem($"posta {a.Label()}", "apri nel browser", () => Mail.OpenWeb(a))));
        Add("scrivi mail", "nuovo messaggio", () => Ui.Open("mailto:"));
        Add("focus avvia / ferma", $"timer di {cfg.Focus.WorkMin} minuti", () => Card<FocusCard>()?.Toggle());
        Add("acqua sorso bevuto", "segna un sorso dalla bottiglia", () => Card<WaterCard>()?.Drink());
        Add("da fare", "scrivi una cosa da fare", () => { Activate(); Card<TodoCard>()?.FocusInput(); });
        Add("volume su", "+10%", () => Card<ScreenCard>()?.VolumeStep(10));
        Add("volume giù", "-10%", () => Card<ScreenCard>()?.VolumeStep(-10));
        Add("volume muto", "audio sì / no", () => Card<ScreenCard>()?.ToggleMute());
        Add("luminosità più", "+10% su tutti gli schermi", () => Card<ScreenCard>()?.BrightStep(10));
        Add("luminosità meno", "-10% su tutti gli schermi", () => Card<ScreenCard>()?.BrightStep(-10));
        Add("luce calda", "accendi / spegni per la sera", () => Card<ScreenCard>()?.ToggleWarm());
        Add("appunti", "apri " + NotesCard.File, () => Ui.Open(Store.PathOf(NotesCard.File), "file"));
        Add("aggiorna", "rileggi tutti i dati", Poller.Refresh);
        Add(CardBase.ShowAll ? "mostra solo le card che servono" : "mostra tutte le card", "anche quelle senza niente da dire", ToggleAll);
        Add("nascondi", cfg.ToggleKey, Toggle);
        Add("impostazioni", "generali", () => OpenSettings());
        items.AddRange(Config.AllCards.Select(c => new PaletteItem($"impostazioni {c.Title.ToLower()}", "", () => OpenSettings(c.Id))));
        Add("esci", "chiudi SmartSidebar", Exit);
        return items;
    }

    void OpenPalette()
    {
        if (_palette != null) { _palette.Close(); return; }
        _palette = new PaletteWindow(PaletteItems());
        _palette.Closed += (_, _) => _palette = null;
        _palette.Show();
    }

    void Palette_Click(object sender, RoutedEventArgs e) => OpenPalette();
    void Refresh_Click(object sender, RoutedEventArgs e) => Poller.Refresh();
    void Settings_Click(object sender, RoutedEventArgs e) => OpenSettings();
    void All_Click(object sender, RoutedEventArgs e) => ToggleAll();

    void ToggleAll()
    {
        AllItem.IsChecked = CardBase.ShowAll = !CardBase.ShowAll;
        foreach (var c in _cards) c.UpdateVisibility();
        Poller.Refresh();
    }

    void Hide_Click(object sender, RoutedEventArgs e) => Toggle();
    void Exit_Click(object sender, RoutedEventArgs e) => Exit();

    void Exit() => Animate(false, Close);

    // ---- AppBar, scorciatoie, animazione

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        HwndSource.FromHwnd(_hwnd).AddHook(WndProc);
        var busy = RegisterHotkeys();
        if (busy.Count > 0)
            MessageBox.Show($"Scorciatoie già usate da un altro programma: {string.Join(", ", busy)}.\n" +
                            "Puoi cambiarle da Impostazioni > Generale (tasto destro sulla barra).", "SmartSidebar");
        Dock();
    }

    protected override void OnClosed(EventArgs e)
    {
        foreach (var c in _cards) c.Shutdown();
        if (Display.Warm > 0) Display.SetWarm(0);  // non lasciare lo schermo arancione dopo la chiusura
        Undock();
        UnregisterHotkeys();
        base.OnClosed(e);
    }

    /// <summary>Attiva le scorciatoie scelte; torna quelle gia' occupate da altri programmi.</summary>
    List<string> RegisterHotkeys()
    {
        var cfg = Config.Current;
        PaletteMenu.InputGestureText = cfg.PaletteKey;
        HideItem.InputGestureText = cfg.ToggleKey;
        PaletteButton.ToolTip = cfg.PaletteKey.Length > 0 ? $"Comandi veloci ({cfg.PaletteKey})" : "Comandi veloci";
        var busy = new List<string>();
        foreach (var (id, text) in new[] { (HotkeyToggle, cfg.ToggleKey), (HotkeyPalette, cfg.PaletteKey) })
            if (Hotkey.Parse(text) is { } h && !h.Register(_hwnd, id)) busy.Add(text);
        return busy;
    }

    void UnregisterHotkeys()
    {
        Hotkey.Unregister(_hwnd, HotkeyToggle);
        Hotkey.Unregister(_hwnd, HotkeyPalette);
    }

    void Dock()
    {
        if (!_docked)
        {
            var abd = NewData();
            abd.uCallbackMessage = _appBarMsg;
            SHAppBarMessage(ABM_NEW, ref abd);
            _docked = true;
        }
        Reposition();
    }

    void Undock()
    {
        if (!_docked) return;
        var abd = NewData();
        SHAppBarMessage(ABM_REMOVE, ref abd);
        _docked = false;
    }

    // Chiede a Windows lo spazio sul bordo scelto dello schermo scelto e ci mette la finestra (pixel fisici).
    void Reposition()
    {
        var screen = Screens.Chosen();
        var right = Config.Current.RightSide;
        // con la scala dello schermo di arrivo, non di quello dove sta adesso
        int width = (int)Math.Round(Width * screen.Scale);
        var b = screen.Bounds;
        var abd = NewData();
        abd.uEdge = right ? ABE_RIGHT : ABE_LEFT;
        abd.rc = new RECT { left = right ? b.Right - width : b.Left, top = b.Top, right = right ? b.Right : b.Left + width, bottom = b.Bottom };
        SHAppBarMessage(ABM_QUERYPOS, ref abd);
        if (right) abd.rc.left = abd.rc.right - width;
        else abd.rc.right = abd.rc.left + width;
        SHAppBarMessage(ABM_SETPOS, ref abd);
        SetWindowPos(_hwnd, IntPtr.Zero, abd.rc.left, abd.rc.top, width, abd.rc.bottom - abd.rc.top,
                     SWP_NOZORDER | SWP_NOACTIVATE);
    }

    // Video o gioco a schermo intero: la barra si fa da parte e torna quando finisce.
    void FullScreen(bool on)
    {
        Topmost = !on;
        if (on) SetWindowPos(_hwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }

    // Spostata su uno schermo con un'altra scala Windows la ridimensiona a modo suo: si rimette a posto.
    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        if (_docked) Dispatcher.BeginInvoke(Reposition);
    }

    void Toggle()
    {
        if (_shown) Animate(false, () => { Undock(); Hide(); });
        else
        {
            // nascosta del tutto: il lato puo' essere cambiato intanto, riparte dal bordo giusto
            if (!IsVisible) { Slide.BeginAnimation(TranslateTransform.XProperty, null); Slide.X = HiddenX; }
            Show(); Dock(); Animate(true);
        }
    }

    // Spostata appena fuori dal suo bordo: da li' entra ed esce.
    double HiddenX => Config.Current.RightSide ? Width : -Width;

    // Scorre da/verso il bordo con dissolvenza; parte dal punto attuale, quindi si puo' invertire a meta'.
    void Animate(bool show, Action? done = null)
    {
        _shown = show;
        var duration = TimeSpan.FromMilliseconds(show ? 280 : 200);
        var ease = new CubicEase { EasingMode = show ? EasingMode.EaseOut : EasingMode.EaseIn };
        var slide = new DoubleAnimation(show ? 0 : HiddenX, duration) { EasingFunction = ease };
        if (done != null) slide.Completed += (_, _) => { if (_shown == show) done(); };
        Slide.BeginAnimation(TranslateTransform.XProperty, slide);
        Panel.BeginAnimation(OpacityProperty, new DoubleAnimation(show ? 1 : 0, duration) { EasingFunction = ease });
    }

    IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && wParam == HotkeyToggle) { Toggle(); handled = true; }
        else if (msg == WM_HOTKEY && wParam == HotkeyPalette) { OpenPalette(); handled = true; }
        else if (msg == _appBarMsg && wParam == ABN_POSCHANGED && _docked) Reposition();
        // schermo collegato o staccato, risoluzione cambiata: se quello scelto non c'e' piu' va sul principale
        else if (msg == WM_DISPLAYCHANGE && _docked) Dispatcher.BeginInvoke(Reposition);
        else if (msg == _appBarMsg && wParam == ABN_FULLSCREENAPP) FullScreen(lParam != 0);
        else if (msg == _taskbarCreated && _docked) { _docked = false; Dock(); }  // Esplora risorse riavviato: ha scordato le barre
        return IntPtr.Zero;
    }

    APPBARDATA NewData() => new() { cbSize = Marshal.SizeOf<APPBARDATA>(), hWnd = _hwnd };

    [StructLayout(LayoutKind.Sequential)]
    struct RECT { public int left, top, right, bottom; }

    [StructLayout(LayoutKind.Sequential)]
    struct APPBARDATA { public int cbSize; public IntPtr hWnd; public int uCallbackMessage; public int uEdge; public RECT rc; public IntPtr lParam; }

    [DllImport("shell32.dll")] static extern IntPtr SHAppBarMessage(uint msg, ref APPBARDATA data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string name);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
}
