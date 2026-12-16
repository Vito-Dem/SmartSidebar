namespace SmartSidebar.Core;

/// <summary>Quando una card ha qualcosa da dire adesso. Le card che non sono qui restano sempre a schermo.</summary>
public static class Smart
{
    /// <summary>Card che sanno farsi da parte, e quando invece compaiono.</summary>
    public static readonly IReadOnlyDictionary<string, string> Cards = new Dictionary<string, string>
    {
        ["claude"] = "compare se Claude lavora, ti aspetta o ha finito da poco (per quanto, lo scegli qui sotto)",
        ["posta"] = "compare se c'è posta da leggere o un account che non si collega",
        ["musica"] = "compare quando parte un brano e se ne va dopo 10 minuti di pausa",
        ["acqua"] = "compare nella fascia oraria dei promemoria, finché la bottiglia non è finita",
        ["pc"] = "compare se processore, memoria o disco sono al limite",
        ["git"] = "compare se c'è un repository con modifiche o commit da mandare o ricevere",
        ["porte"] = "compare se c'è un server di sviluppo acceso",
        ["meteo"] = "compare se hai scelto la città e c'è la connessione",
        ["focus"] = "compare mentre il timer va; si avvia dai comandi veloci scrivendo «focus»",
    };

    /// <summary>Qui il pulsante per partire sta nella card: di partenza resta a schermo.</summary>
    public static readonly string[] AlwaysByDefault = ["focus"];

    static readonly TimeSpan PauseFor = TimeSpan.FromMinutes(10);

    /// <summary>Le sessioni che contano ancora: quelle finite da piu' di <paramref name="doneFor"/> sono solo finestre rimaste aperte.</summary>
    public static List<ClaudeSession> Current(IEnumerable<ClaudeSession> list, DateTime now, TimeSpan doneFor) =>
        list.Where(s => s.State != ClaudeState.Done || now - s.Since < doneFor).ToList();

    public static bool HasNews(MailFeed m) => m.Unread > 0 || m.Errors.Count > 0 || m.Items.Any(i => i.Unread);

    /// <param name="lastPlayed">Ultima volta che si e' sentito qualcosa; null se mai da quando la barra e' aperta.</param>
    public static bool IsMusicOn(string state, DateTime? lastPlayed, DateTime now) =>
        state == "playing" || (state == "paused" && now - lastPlayed < PauseFor);

    /// <summary>Cosa non va nel PC, o "" se e' tutto tranquillo. <paramref name="cpu"/>: media degli ultimi secondi, non il picco.</summary>
    public static string PcTrouble(double cpu, SystemStats s) =>
        cpu > 85 ? "sotto sforzo" : s.MemPct > 90 ? "memoria quasi piena" : s.DiskTight ? "disco quasi pieno" : "";
}
