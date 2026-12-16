using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using MailKit.Security;
using SmartSidebar.Core;

/// <summary>Il client di posta contro un finto server IMAP in locale.</summary>
public class MailTests
{
    [Fact]
    public async Task ReadsLatestWithoutMarkingThemRead()
    {
        using var server = new FakeImap();
        var (items, unread) = await Mail.Fetch(server.Account(), "segreta", 2, onlyUnread: false, SecureSocketOptions.None);

        Assert.Equal(7, unread);
        Assert.Equal(["Più sconti", "Riunione"], items.Select(m => m.Subject));
        Assert.Equal(["negozio@example.com", "Anna Bianchi"], items.Select(m => m.Sender));
        Assert.Equal([false, true], items.Select(m => m.Unread));
        Assert.Equal("m3@example.com", items[1].MessageId);
        Assert.Equal(new DateTime(2026, 12, 13, 9, 30, 0, DateTimeKind.Utc), items[1].Time.ToUniversalTime());
        Assert.Contains(server.Commands, c => c.StartsWith("EXAMINE"));
        Assert.DoesNotContain(server.Commands, c => c.StartsWith("SELECT") || c.StartsWith("STORE"));
    }

    [Fact]
    public async Task OnlyUnread()
    {
        using var server = new FakeImap();
        var (items, _) = await Mail.Fetch(server.Account(), "segreta", 5, onlyUnread: true, SecureSocketOptions.None);
        Assert.Equal(["Riunione"], items.Select(m => m.Subject));
    }

    [Fact]
    public async Task WrongPasswordIsExplained()
    {
        using var server = new FakeImap();
        var e = await Assert.ThrowsAsync<AuthenticationException>(() => Mail.Fetch(server.Account(), "sbagliata", 2, false, SecureSocketOptions.None));
        Assert.StartsWith("accesso rifiutato", Mail.Explain(e, server.Account()));
    }

    [Fact]
    public async Task RefusesToTalkInTheClear()
    {
        using var server = new FakeImap();
        var starttls = server.Account();
        starttls.StartTls = true;
        await Assert.ThrowsAsync<NotSupportedException>(() => Mail.Fetch(starttls, "segreta", 2, false));
        Assert.DoesNotContain(server.Commands, c => c.StartsWith("LOGIN"));
    }

    [Fact]
    public void PasswordIsEncrypted()
    {
        var s = Secret.Protect("caffè 123");
        Assert.DoesNotContain("123", s);
        Assert.Equal("caffè 123", Secret.Reveal(s));
        Assert.Null(Secret.Reveal("bm9uIHZhbGlkbw=="));
        Assert.Null(Secret.Reveal("non base64!"));
    }

    [Theory]
    [InlineData("mario@gmail.com", "imap.gmail.com")]
    [InlineData("Mario@LIBERO.it", "imapmail.libero.it")]
    [InlineData("info@miodominio.it", null)]
    public void FindsTheServer(string email, string? host) => Assert.Equal(host, Mail.ProviderFor(email)?.Host);

    sealed class FakeImap : IDisposable
    {
        readonly TcpListener _l = new(IPAddress.Loopback, 0);
        public readonly List<string> Commands = [];

        public FakeImap() { _l.Start(); _ = Serve(); }
        public void Dispose() => _l.Stop();

        public MailAccount Account() => new() { Email = "io@example.com", Name = "Prova", Host = "127.0.0.1", Port = ((IPEndPoint)_l.LocalEndpoint).Port };

        static string Row(int n, string flags, string date, string subject, string name, string box) =>
            $"* {n} FETCH (UID {n + 100} FLAGS ({flags}) INTERNALDATE \"{date}\" ENVELOPE (\"{date}\" \"{subject}\" ((" +
            $"{name} NIL \"{box}\" \"example.com\")) NIL NIL NIL NIL NIL NIL \"<m{n}@example.com>\"))\r\n";

        async Task Serve()
        {
            using var c = await _l.AcceptTcpClientAsync();
            using var r = new StreamReader(c.GetStream(), Encoding.ASCII);
            async Task Send(string s) => await c.GetStream().WriteAsync(Encoding.ASCII.GetBytes(s));
            await Send("* OK pronto\r\n");
            while (await r.ReadLineAsync() is { } line)
            {
                var tag = line.Split(' ')[0];
                var cmd = line[(tag.Length + 1)..];
                if (cmd.StartsWith("UID ")) cmd = cmd[4..];
                Commands.Add(cmd);
                var ok = true;
                var two = Row(2, "\\Seen", "12-Dec-2026 18:00:00 +0000", "=?utf-8?Q?Pi=C3=B9_sconti?=", "NIL", "negozio");
                var three = Row(3, "", "13-Dec-2026 09:30:00 +0000", "Riunione", "\"Anna Bianchi\"", "anna");
                switch (cmd.Split(' ')[0])
                {
                    case "CAPABILITY": await Send("* CAPABILITY IMAP4rev1\r\n"); break;
                    case "LOGIN": ok = cmd.Contains("segreta"); break;
                    case "LIST": await Send(cmd.Contains("INBOX") ? "* LIST () \"/\" INBOX\r\n" : "* LIST (\\Noselect) \"/\" \"\"\r\n"); break;
                    case "STATUS": await Send("* STATUS INBOX (UNSEEN 7)\r\n"); break;
                    case "EXAMINE": await Send("* FLAGS (\\Seen)\r\n* 3 EXISTS\r\n* 0 RECENT\r\n* OK [UIDVALIDITY 1] ok\r\n* OK [UIDNEXT 104] ok\r\n"); break;
                    case "SEARCH": await Send("* SEARCH 103\r\n"); break;
                    case "FETCH": await Send(cmd.StartsWith("FETCH 103") ? three : two + three); break;
                    case "LOGOUT": await Send("* BYE ciao\r\n"); break;
                }
                await Send(ok ? $"{tag} OK {(cmd.StartsWith("EXAMINE") ? "[READ-ONLY] " : "")}fatto\r\n" : $"{tag} NO [AUTHENTICATIONFAILED] credenziali errate\r\n");
            }
        }
    }
}
