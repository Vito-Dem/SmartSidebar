using System.Windows;
using System.Windows.Controls;
using SmartSidebar.Core;

namespace SmartSidebar.Settings;

/// <summary>Posta: quanti account si vogliono, ognuno nel suo riquadro, piu' le opzioni della card.</summary>
public class MailPage : SettingsPage
{
    readonly TextBox _every, _count;
    readonly CheckBox _unread;
    readonly StackPanel _list = new();

    public MailPage(Config cfg) : base(cfg)
    {
        _every = Input(cfg.Mail.EveryMin.ToString());
        _count = Input(cfg.Mail.Count.ToString());
        _unread = Check("Mostra solo quelle da leggere", cfg.Mail.OnlyUnread);
        foreach (var a in cfg.Mail.Accounts) AddBox(a, open: false);
        if (cfg.Mail.Accounts.Count == 0) AddBox(new MailAccount(), open: true);
        Add(Label("Account"), _list, Chip("+ Aggiungi un account", "Mint", () => AddBox(new MailAccount(), open: true)),
            Note("Le password vengono cifrate da Windows e si possono leggere solo con il tuo utente, su questo PC."),
            Columns([1, 1], Field("Controlla ogni (minuti)", _every), Field("Quante mail mostrare", _count)), _unread);
    }

    void AddBox(MailAccount a, bool open)
    {
        var box = new AccountBox(a, open);
        box.Removed += () => _list.Children.Remove(box);
        _list.Children.Add(box);
    }

    public override string? Apply()
    {
        var list = new List<MailAccount>();
        foreach (var box in _list.Children.OfType<AccountBox>().Where(b => !b.IsBlank))
        {
            if (box.Validate(out var a) is { } error) { box.Expand(true); return error; }
            list.Add(a);
        }
        if (!Number(_every, 1, 120, out var every)) return "Controllo della posta: da 1 a 120 minuti.";
        if (!Number(_count, 1, 30, out var count)) return "Mail da mostrare: da 1 a 30.";
        Cfg.Mail = new MailSettings { Accounts = list, EveryMin = every, Count = count, OnlyUnread = _unread.IsChecked == true };
        return null;
    }

    /// <summary>Un account: chiuso mostra nome e server, aperto i campi.</summary>
    class AccountBox : Border
    {
        readonly MailAccount _old;
        readonly TextBox _email, _name, _host, _port, _user, _web;
        readonly PasswordBox _password = new() { Style = Res<Style>("Secret") };
        readonly ComboBox _provider, _security;
        readonly TextBlock _title = new() { FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
        readonly TextBlock _sub = new() { Style = Res<Style>("Small") };
        readonly TextBlock _note = Note("");
        readonly TextBlock _result = new() { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
        readonly StackPanel _fields = new(), _server = new();
        readonly Button _toggle, _test;

        public event Action? Removed;

        public AccountBox(MailAccount a, bool open)
        {
            _old = a;
            Background = Ui.Brush("CardBg");
            CornerRadius = new CornerRadius(14);
            Padding = new Thickness(14, 10, 14, 12);
            Margin = new Thickness(0, 0, 0, 10);

            _email = Input(a.Email);
            _name = Input(a.Name);
            _host = Input(a.Host);
            _port = Input(a.Port.ToString());
            _user = Input(a.User);
            _web = Input(a.WebUrl);
            _security = Combo(["TLS", "STARTTLS"], a.StartTls ? 1 : 0);
            _provider = Combo(Mail.Providers.Select(p => p.Name).Append("Altro (server IMAP)"), ProviderIndex(a.Host));

            _toggle = Icon("", "", () => Expand(_fields.Visibility != Visibility.Visible));
            var tools = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            tools.Children.Add(_toggle);
            tools.Children.Add(Icon("", "Togli questo account", () => Removed?.Invoke()));
            var titles = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            titles.Children.Add(_title);
            titles.Children.Add(_sub);
            var head = new DockPanel();
            DockPanel.SetDock(tools, Dock.Right);
            head.Children.Add(tools);
            head.Children.Add(titles);

            _fields.Children.Add(Columns([1, 1], Field("Indirizzo email", _email), Field("Servizio di posta", _provider)));
            _fields.Children.Add(Columns([1, 1],
                Field(a.Password.Length > 0 ? "Password (salvata: scrivi per cambiarla)" : "Password", _password),
                Field("Nome da mostrare (facoltativo)", _name)));
            _fields.Children.Add(_note);
            _server.Children.Add(Columns([4, 1.4, 2], Field("Server IMAP", _host), Field("Porta", _port), Field("Sicurezza", _security)));
            _server.Children.Add(Columns([1, 1], Field("Utente (se diverso dall'indirizzo)", _user), Field("Pagina web della posta (facoltativa)", _web)));
            _fields.Children.Add(_server);
            _test = Chip("Prova il collegamento", "Sky", Test);
            var test = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
            test.Children.Add(_test);
            test.Children.Add(_result);
            _fields.Children.Add(test);

            var body = new StackPanel();
            body.Children.Add(head);
            body.Children.Add(_fields);
            Child = body;

            // l'indirizzo basta a capire i servizi piu' comuni; con un dominio proprio si sceglie a mano
            _email.TextChanged += (_, _) =>
            {
                if (Mail.ProviderFor(_email.Text) is { } p) _provider.SelectedIndex = Array.IndexOf(Mail.Providers, p);
            };
            _provider.SelectionChanged += (_, _) => ProviderChanged();
            _security.SelectionChanged += (_, _) =>
            {
                if (_port.Text is "993" or "143") _port.Text = _security.SelectedIndex == 0 ? "993" : "143";
            };
            ShowProvider();
            Expand(open);
        }

        public bool IsBlank => _old.Email.Length == 0 && _email.Text.Trim().Length == 0 && _password.Password.Length == 0 && _host.Text.Trim().Length == 0;

        static int ProviderIndex(string host)
        {
            if (host.Length == 0) return -1;  // account nuovo: ancora da scegliere
            var i = Array.FindIndex(Mail.Providers, p => p.Host.Equals(host, StringComparison.OrdinalIgnoreCase));
            return i >= 0 ? i : Mail.Providers.Length;
        }

        MailProvider? Provider => _provider.SelectedIndex >= 0 && _provider.SelectedIndex < Mail.Providers.Length ? Mail.Providers[_provider.SelectedIndex] : null;

        void ProviderChanged()
        {
            _host.Text = Provider?.Host ?? "";
            _web.Text = Provider?.WebUrl ?? "";
            _security.SelectedIndex = 0;
            _port.Text = "993";
            ShowProvider();
        }

        void ShowProvider()
        {
            var p = Provider;
            _note.Text = p?.Note ?? "";
            _note.Foreground = Ui.Brush(p?.Note == Mail.MicrosoftNote ? "Coral" : "Butter");
            _note.Visibility = _note.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            // server, porta e utente si vedono solo se servono davvero
            var custom = _provider.SelectedIndex == Mail.Providers.Length;
            _server.Visibility = custom || _old.User.Length > 0 || _old.StartTls ? Visibility.Visible : Visibility.Collapsed;
            _result.Text = "";
        }

        public void Expand(bool open)
        {
            _fields.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            _toggle.Content = open ? "" : "";
            _toggle.ToolTip = open ? "Chiudi" : "Modifica";
            string email = _email.Text.Trim(), name = _name.Text.Trim();
            _title.Text = name.Length > 0 ? name : email.Length > 0 ? email : "Nuovo account";
            _sub.Text = name.Length > 0 ? $"{email} · {_host.Text}" : _host.Text;
            _sub.Visibility = _sub.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>L'account come scritto nei campi; torna il testo dell'errore, o null.</summary>
        public string? Validate(out MailAccount a)
        {
            a = new MailAccount
            {
                Id = _old.Id, Email = _email.Text.Trim(), Name = _name.Text.Trim(), User = _user.Text.Trim(), Host = _host.Text.Trim(),
                StartTls = _security.SelectedIndex == 1, WebUrl = _web.Text.Trim(), Password = _old.Password,
            };
            if (a.Email.IndexOf('@') < 1) return "Posta: scrivi l'indirizzo email completo.";
            if (a.Host.Length == 0) return $"{a.Email}: scegli il servizio di posta o scrivi il server IMAP.";
            if (Uri.CheckHostName(a.Host) == UriHostNameType.Unknown) return $"{a.Email}: «{a.Host}» non è un nome di server valido.";
            if (!Number(_port, 1, 65535, out var port)) return $"{a.Email}: la porta è un numero da 1 a 65535.";
            if (a.WebUrl.Length > 0 && !Mail.IsWebUrl(a.WebUrl)) return $"{a.Email}: la pagina web deve iniziare con https://";
            a.Port = port;
            // la password salvata vale solo per il server a cui era destinata
            if (a.Host != _old.Host) a.Password = "";
            if (_password.Password.Length > 0) a.Password = Secret.Protect(CleanPassword(a.Host));
            return a.Password.Length == 0 ? $"{a.Email}: manca la password." : null;
        }

        // Google mostra la password per le app a gruppi di quattro lettere: gli spazi non ne fanno parte
        string CleanPassword(string host) =>
            host == "imap.gmail.com" ? _password.Password.Replace(" ", "").Replace(" ", "") : _password.Password;

        async void Test()
        {
            void Say(string text, string color) { _result.Text = text; _result.Foreground = Ui.Brush(color); }
            if (Validate(out var a) is { } error) { Say(error, "Coral"); return; }
            if (Secret.Reveal(a.Password) is not { } password) { Say("Riscrivi la password: quella salvata non si può più leggere.", "Coral"); return; }
            Say("Mi collego…", "Sub");
            _test.IsEnabled = false;
            try
            {
                var (_, unread) = await Task.Run(() => Mail.Fetch(a, password, 1, onlyUnread: false));
                Say(unread == 1 ? "Funziona ✓ 1 mail da leggere" : $"Funziona ✓ {unread} mail da leggere", "Mint");
            }
            catch (Exception e)
            {
                Store.Log($"prova posta, {a.Host}: {e.GetType().Name}: {e.Message}");
                var text = Mail.Explain(e, a);
                Say(char.ToUpper(text[0]) + text[1..], "Coral");
            }
            finally { _test.IsEnabled = true; }
        }
    }
}
