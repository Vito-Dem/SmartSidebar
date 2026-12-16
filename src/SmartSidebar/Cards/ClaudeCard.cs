using System.Windows;
using System.Windows.Controls;
using SmartSidebar.Core;

namespace SmartSidebar.Cards;

/// <summary>Le sessioni di Claude Code aperte: chi ti aspetta, chi ha finito, chi sta lavorando. Clic per aprirle.</summary>
public class ClaudeCard : ListCard
{
    const string ToastKey = "claude:";
    static readonly ClaudeWatch Watch = new();  // statico: ricreare la card non deve ripetere gli avvisi

    public ClaudeCard() => Poller.Every(this, TimeSpan.FromSeconds(2), Claude.Read, r => Render(r.Sessions, r.InFront));

    void Render(List<ClaudeSession> list, bool appInFront)
    {
        var cfg = Config.Current.Claude;
        var current = Smart.Current(list, DateTime.Now, TimeSpan.FromMinutes(Math.Max(0, cfg.DoneMinutes)));
        Useful = current.Count > 0;
        var waiting = list.Count(s => s.State == ClaudeState.Waiting);
        Extra = waiting == 1 ? "1 ti aspetta" : waiting > 1 ? $"{waiting} ti aspettano" : "";
        Highlight(waiting > 0);
        Show((ShowsEverything ? list : current).Take(8).Select(Row), "Nessuna sessione di Claude Code aperta");

        var (alert, clear) = Watch.Update(list, appInFront, DateTime.Now);
        foreach (var id in clear) Toast.Dismiss(ToastKey + id);
        // con la barra nascosta o dietro un programma a schermo intero non si vede: niente animazione a vuoto
        Attention(cfg.Animate && IsVisible && Application.Current.MainWindow is { Topmost: true } && ClaudeWatch.NeedsAnswer(list, appInFront, DateTime.Now));
        foreach (var s in alert.Where(s => s.State == ClaudeState.Waiting ? cfg.AlertWaiting : cfg.AlertDone))
        {
            if (cfg.Sound) Native.MessageBeep(0x40);
            (string, Action)[] open = s.AppId.Length > 0 ? [("Apri", () => Claude.Open(s))] : [];
            Toast.Show(ToastKey + s.Id, s.State == ClaudeState.Waiting ? "Claude ti aspetta" : "Claude ha finito", s.Ask.Length > 0 ? $"{s.Name}\n{s.Ask}" : s.Name, Info.Color, open);
        }
    }

    static Button Row(ClaudeSession s)
    {
        var (text, color) = s.State switch
        {
            ClaudeState.Waiting => ("ti aspetta", "Peach"),
            ClaudeState.Done => ("ha finito", "Mint"),
            _ => ("al lavoro", "Muted"),
        };
        var pill = Pill(text, Ui.Brush(color));
        pill.Margin = new Thickness(6, 0, 0, 0);
        var row = Row(TwoLines(s.Name, $"{(s.Ask.Length > 0 ? s.Ask : s.Project)} · {Ui.Ago(s.Since)}"), pill, () => Claude.Open(s));
        var about = s.Ask.Length > 0 ? $"{s.Name}\n{s.Ask}" : s.Name;
        row.ToolTip = s.AppId.Length > 0 ? $"{about}\nClic per aprirla" : $"{about}\nAperta in un terminale o in un editor";
        return row;
    }
}
