using System.Collections.Concurrent;
using System.IO;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Search;
using MailKit.Security;

namespace SmartSidebar.Core;

public class MailAccount
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    /// <summary>Nome mostrato nella card; se manca, l'indirizzo.</summary>
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    /// <summary>Utente per l'accesso, solo se diverso dall'indirizzo.</summary>
    public string User { get; set; } = "";
    public string Host { get; set; } = "";
    public int Port { get; set; } = 993;
    /// <summary>False: TLS da subito (porta 993). True: STARTTLS (porta 143). In chiaro non e' previsto.</summary>
    public bool StartTls { get; set; }
    /// <summary>Password cifrata: vedi <see cref="Secret"/>.</summary>
    public string Password { get; set; } = "";
    /// <summary>Pagina da aprire al clic; puo' mancare.</summary>
    public string WebUrl { get; set; } = "";

    public string Label() => Name.Length > 0 ? Name : Email;
    public string Login() => User.Length > 0 ? User : Email;
}

public class MailSettings
{
    public int EveryMin { get; set; } = 3;
    public int Count { get; set; } = 5;
    public bool OnlyUnread { get; set; }
    public List<MailAccount> Accounts { get; set; } = [];
}

/// <summary>Testo cifrato da Windows (DPAPI): si rilegge solo con questo utente su questo PC.</summary>
public static class Secret
{
    static readonly byte[] Extra = Encoding.UTF8.GetBytes("SmartSidebar.Mail");

    public static string Protect(string text) =>
        Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(text), Extra, DataProtectionScope.CurrentUser));

    /// <summary>Null se non si puo' decifrare (config.json copiato da un altro PC o utente).</summary>
    public static string? Reveal(string secret)
    {
        try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(secret), Extra, DataProtectionScope.CurrentUser)); }
        catch (Exception e) when (e is CryptographicException or FormatException) { return null; }
    }
}

public record MailProvider(string Name, string Host, string WebUrl, string[] Domains, string Note = "");

public record MailItem(string AccountId, string Account, string Sender, string Subject, DateTime Time, bool Unread, string MessageId);

public record MailFeed(List<MailItem> Items, int Unread, List<(string Account, string Error)> Errors);

/// <summary>Posta in arrivo degli account IMAP scelti. Sola lettura: nessuna mail viene segnata come letta.</summary>
public static class Mail
{
    public const string MicrosoftNote = "Microsoft non accetta più utente e password per leggere la posta da altri programmi: " +
                                        "gli account Outlook, Hotmail e Microsoft 365 qui non funzionano.";

    public static readonly MailProvider[] Providers =
    [
        new("Gmail / Google Workspace", "imap.gmail.com", "https://mail.google.com/mail/", ["gmail.com", "googlemail.com"],
            "Google vuole una «password per le app», non quella dell'account: si crea su myaccount.google.com/apppasswords " +
            "(serve la verifica in due passaggi)."),
        new("Libero", "imapmail.libero.it", "https://mail.libero.it", ["libero.it", "iol.it", "inwind.it", "blu.it", "giallo.it"],
            "Se l'accesso viene rifiutato, controlla nelle impostazioni di Libero Mail che i programmi esterni siano permessi."),
        new("Virgilio", "in.virgilio.it", "https://mail.virgilio.it", ["virgilio.it"]),
        new("Tiscali", "imap.tiscali.it", "https://mail.tiscali.it", ["tiscali.it"]),
        new("Aruba", "imaps.aruba.it", "https://webmail.aruba.it", ["aruba.it", "technet.it"]),
        new("Aruba PEC", "imaps.pec.aruba.it", "https://webmail.pec.it", ["pec.it", "arubapec.it"]),
        new("Yahoo", "imap.mail.yahoo.com", "https://mail.yahoo.com", ["yahoo.it", "yahoo.com", "ymail.com"],
            "Yahoo vuole una «password per le app», creata dalla sicurezza dell'account."),
        new("iCloud", "imap.mail.me.com", "https://www.icloud.com/mail", ["icloud.com", "me.com", "mac.com"],
            "Apple vuole una «password specifica per le app», creata su account.apple.com."),
        new("Outlook / Microsoft 365", "outlook.office365.com", "https://outlook.live.com",
            ["outlook.com", "outlook.it", "hotmail.com", "hotmail.it", "live.com", "live.it", "msn.com"], MicrosoftNote),
    ];

    public static MailProvider? ProviderFor(string email)
    {
        var domain = email[(email.LastIndexOf('@') + 1)..].Trim().ToLowerInvariant();
        return Providers.FirstOrDefault(p => p.Domains.Contains(domain));
    }

    record Mailbox(List<MailItem> Items, int Unread, string Error = "", bool Stop = false);

    static readonly ConcurrentDictionary<string, Mailbox> Boxes = new();

    /// <summary>Impostazioni cambiate: si riprova anche con gli account che avevano rifiutato l'accesso.</summary>
    public static void Reset()
    {
        var ids = Config.Current.Mail.Accounts.Select(a => a.Id).ToHashSet();
        foreach (var id in Boxes.Keys)
            if (!ids.Contains(id)) Boxes.TryRemove(id, out _);
            else if (Boxes.TryGetValue(id, out var b)) Boxes[id] = b with { Error = "", Stop = false };
    }

    public static async Task<MailFeed> Read()
    {
        var cfg = Config.Current.Mail;
        await Task.WhenAll(cfg.Accounts.Select(a => Update(a, cfg)));
        return Last();
    }

    /// <summary>Quello che si sa gia', senza collegarsi.</summary>
    public static MailFeed Last()
    {
        var cfg = Config.Current.Mail;
        var boxes = cfg.Accounts.Where(a => Boxes.ContainsKey(a.Id)).Select(a => (Account: a, Box: Boxes[a.Id])).ToList();
        return new(boxes.SelectMany(b => b.Box.Items).OrderByDescending(m => m.Time).Take(Math.Clamp(cfg.Count, 1, 30)).ToList(),
                   boxes.Sum(b => b.Box.Unread),
                   boxes.Where(b => b.Box.Error.Length > 0).Select(b => (b.Account.Label(), b.Box.Error)).ToList());
    }

    static async Task Update(MailAccount a, MailSettings cfg)
    {
        var old = Boxes.GetValueOrDefault(a.Id) ?? new([], 0);
        if (old.Stop) return;  // password rifiutata: insistere farebbe bloccare l'account
        try
        {
            var password = Secret.Reveal(a.Password);
            if (password == null) { Boxes[a.Id] = old with { Error = "password da reinserire nelle impostazioni", Stop = true }; return; }
            var (items, unread) = await Fetch(a, password, Math.Clamp(cfg.Count, 1, 30), cfg.OnlyUnread);
            Boxes[a.Id] = new(items, unread);
        }
        catch (Exception e)
        {
            var text = Explain(e, a);
            if (text != old.Error) Store.Log($"posta, {a.Host}: {e.GetType().Name}: {e.Message}");
            Boxes[a.Id] = old with { Error = text, Stop = e is AuthenticationException };
        }
    }

    /// <summary>Le ultime mail della posta in arrivo e quante sono da leggere.</summary>
    public static async Task<(List<MailItem> Items, int Unread)> Fetch(MailAccount a, string password, int count, bool onlyUnread,
                                                                       SecureSocketOptions? security = null)
    {
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(40));
        using var c = new ImapClient { Timeout = 20_000 };
        await c.ConnectAsync(a.Host, a.Port, security ?? (a.StartTls ? SecureSocketOptions.StartTls : SecureSocketOptions.SslOnConnect), stop.Token);
        await c.AuthenticateAsync(a.Login(), password, stop.Token);
        await c.Inbox.StatusAsync(StatusItems.Unread, stop.Token);
        var unread = c.Inbox.Unread;
        await c.Inbox.OpenAsync(FolderAccess.ReadOnly, stop.Token);

        const MessageSummaryItems What = MessageSummaryItems.Envelope | MessageSummaryItems.Flags | MessageSummaryItems.InternalDate;
        IList<IMessageSummary> found = [];
        if (onlyUnread)
        {
            var ids = (await c.Inbox.SearchAsync(SearchQuery.NotSeen, stop.Token)).OrderBy(u => u.Id).TakeLast(count).ToList();
            if (ids.Count > 0) found = await c.Inbox.FetchAsync(ids, What, stop.Token);
        }
        else if (c.Inbox.Count > 0)
            found = await c.Inbox.FetchAsync(Math.Max(0, c.Inbox.Count - count), -1, What, stop.Token);

        var items = found.Select(m =>
        {
            var from = m.Envelope?.From.Mailboxes.FirstOrDefault();
            return new MailItem(a.Id, a.Label(), OneLine(string.IsNullOrWhiteSpace(from?.Name) ? from?.Address : from.Name),
                                OneLine(m.Envelope?.Subject), (m.InternalDate ?? m.Date).LocalDateTime,
                                !(m.Flags ?? MessageFlags.None).HasFlag(MessageFlags.Seen), m.Envelope?.MessageId ?? "");
        }).ToList();
        await c.DisconnectAsync(true, stop.Token);
        return (items, unread);
    }

    static string OneLine(string? s) => string.Join(' ', (s ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    public static string Explain(Exception e, MailAccount a) => e switch
    {
        AuthenticationException when a.Host.EndsWith("office365.com", StringComparison.OrdinalIgnoreCase) => "Microsoft non accetta più l'accesso con password",
        AuthenticationException when a.Host == "imap.gmail.com" => "accesso rifiutato: serve la password per le app di Google",
        AuthenticationException => "accesso rifiutato: controlla utente e password",
        SslHandshakeException => "connessione sicura non riuscita: controlla server, porta e tipo di sicurezza",
        SocketException or IOException or OperationCanceledException or TimeoutException => "server non raggiungibile",
        NotSupportedException => "il server non offre una connessione sicura su questa porta",
        _ => "errore del server di posta",
    };

    /// <summary>Apre la mail (Gmail) o la pagina della posta dell'account.</summary>
    public static void OpenWeb(MailAccount a, string messageId = "")
    {
        if (!IsWebUrl(a.WebUrl)) return;
        var url = a.WebUrl;
        if (new Uri(url).Host == "mail.google.com")
        {
            url = "https://mail.google.com/mail/?authuser=" + Uri.EscapeDataString(a.Email);  // l'account giusto fra quelli aperti
            if (messageId.Length > 0) url += "#search/" + Uri.EscapeDataString("rfc822msgid:" + messageId);
        }
        Ui.OpenUrl(url);
    }

    public static bool IsWebUrl(string url) => Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme is "https" or "http";
}
