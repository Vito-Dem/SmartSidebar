using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SmartSidebar.Core;

namespace SmartSidebar.Cards;

/// <summary>Card fatta di righe cliccabili, con un testo quando la lista e' vuota.</summary>
public abstract class ListCard : CardBase
{
    protected readonly StackPanel List = new();

    protected ListCard() => Content = List;

    protected void Show(IEnumerable<UIElement> rows, string empty)
    {
        List.Children.Clear();
        foreach (var r in rows) List.Children.Add(r);
        if (List.Children.Count == 0)
            List.Children.Add(new TextBlock { Text = empty, Style = Res<Style>("Small"), TextWrapping = TextWrapping.Wrap });
    }

    protected static T Res<T>(string key) => (T)Application.Current.Resources[key];

    protected static Button Row(UIElement left, UIElement? right, Action click)
    {
        var dock = new DockPanel();
        if (right != null) { DockPanel.SetDock(right, Dock.Right); dock.Children.Add(right); }
        dock.Children.Add(left);
        var b = new Button { Style = Res<Style>("RowButton"), Content = dock };
        b.Click += (_, _) => click();
        return b;
    }

    protected static Border Pill(string text, Brush bg) =>
        new() { Style = Res<Style>("Pill"), Background = bg, Child = new TextBlock { Text = text }, VerticalAlignment = VerticalAlignment.Center };

    protected static TextBlock Text(string text, string style = "Bold") =>
        new() { Text = text, Style = Res<Style>(style), VerticalAlignment = VerticalAlignment.Center };

    protected static StackPanel TwoLines(string top, string bottom)
    {
        var s = new StackPanel();
        s.Children.Add(Text(top));
        s.Children.Add(Text(bottom, "Small"));
        return s;
    }
}

/// <summary>Servizi scelti nelle impostazioni: acceso se la porta risponde o la named pipe esiste.</summary>
public class ServicesCard : ListCard
{
    public ServicesCard() =>
        Poller.Every(this, TimeSpan.FromSeconds(5), () => DevSources.Services(Config.Current), Render);

    void Render(List<ServiceState> list)
    {
        Extra = list.Count > 0 ? $"{list.Count(s => s.Up)} di {list.Count} accesi" : "";
        Show(list.Select(s => Row(
                Text(s.Name),
                Pill(s.Up ? (s.Port > 0 ? $":{s.Port}" : "acceso") : "spento", Ui.Brush(s.Up ? "Mint" : "Muted")),
                () => { if (s.Up && s.Port > 0) Ui.Open($"http://localhost:{s.Port}"); })),
             "Nessun servizio: aggiungili dalle impostazioni di questa card.");
    }
}

/// <summary>Dev server in ascolto in locale: clic per aprirli nel browser.</summary>
public class PortsCard : ListCard
{
    public PortsCard() =>
        Poller.Every(this, TimeSpan.FromSeconds(15), () => DevSources.Ports(Config.Current), Render);

    void Render(List<PortRow> rows)
    {
        Useful = rows.Count > 0;
        Extra = rows.Count > 0 ? rows.Count.ToString() : "";
        string[] colors = ["Peach", "Rose", "Sky", "Lilac", "Mint", "Butter"];
        Show(rows.Take(10).Select((p, i) =>
             {
                 var left = new StackPanel { Orientation = Orientation.Horizontal };
                 left.Children.Add(Pill($":{p.Port}", Ui.Brush(colors[i % colors.Length])));
                 left.Children.Add(Text(p.Kind));
                 return (UIElement)Row(left, Text(p.Project, "Small"), () => Ui.Open($"http://localhost:{p.Port}"));
             }),
             "Nessun dev server acceso");
    }
}

/// <summary>Repository in projectsRoot con modifiche o commit da mandare/ricevere.</summary>
public class GitCard : ListCard
{
    public GitCard() =>
        Poller.Every(this, TimeSpan.FromSeconds(90), () => DevSources.Git(Config.Current), Render);

    void Render(List<RepoState> repos)
    {
        var dirty = repos.Where(r => r.Changes + r.Ahead + r.Behind > 0)
                         .OrderByDescending(r => r.Changes + r.Ahead + r.Behind).ToList();
        Useful = dirty.Count > 0 || repos.Count == 0;  // nessun repository: la cartella e' da sistemare, meglio dirlo
        Extra = repos.Count > 0 ? $"{repos.Count - dirty.Count} di {repos.Count} in ordine" : "";
        var empty = repos.Count == 0 ? "Nessun repository in " + Path.GetFileName(Config.Expand(Config.Current.ProjectsRoot).TrimEnd('\\'))
                                     : "Tutto in ordine, niente lavoro a metà ✿";
        Show(dirty.Take(10).Select(g =>
             {
                 var caps = new StackPanel { Orientation = Orientation.Horizontal };
                 if (g.Changes > 0) caps.Children.Add(Pill($"{g.Changes} modific{(g.Changes == 1 ? "a" : "he")}", Ui.Brush("Butter")));
                 if (g.Ahead > 0) caps.Children.Add(Pill($"↑{g.Ahead}", Ui.Brush("Mint")));
                 if (g.Behind > 0) caps.Children.Add(Pill($"↓{g.Behind}", Ui.Brush("Rose")));
                 var row = Row(TwoLines(g.Name, g.Branch), caps, () => Ui.OpenRepo(g.Path));
                 row.ContextMenu = Menu(g.Path);
                 return (UIElement)row;
             }),
             empty);
    }

    // il clic apre quello scelto nelle impostazioni; qui ci sono tutti
    static ContextMenu Menu(string path)
    {
        var m = new ContextMenu();
        void Add(string label, Action act)
        {
            var i = new MenuItem { Header = label };
            i.Click += (_, _) => act();
            m.Items.Add(i);
        }
        var client = Config.Current.GitClient;
        if (client.IsSet) Add($"Apri in {client.Name}", () => Ui.OpenInGitClient(path));
        Add("Apri in VS Code", () => Ui.OpenProject(path));
        Add("Apri la cartella", () => Ui.Open(path, "folder"));
        return m;
    }
}

/// <summary>Pulsanti per aprire cartelle, programmi e indirizzi scelti nelle impostazioni.</summary>
public class ActionsCard : CardBase
{
    public ActionsCard()
    {
        var wrap = new WrapPanel();
        foreach (var a in Config.Current.Actions)
        {
            var content = new StackPanel { Width = 70 };
            content.Children.Add(new TextBlock
            {
                Text = a.Glyph, FontFamily = (FontFamily)Application.Current.Resources["Icons"], FontSize = 18,
                Foreground = Ui.ColorFor(a.Label), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 4),
            });
            content.Children.Add(new TextBlock
            {
                Text = a.Label, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
            });
            var b = new Button { Style = (Style)Application.Current.Resources["RowButton"], Content = content, ToolTip = a.Target };
            b.Click += (_, _) => Ui.Open(a.Target, a.Kind);
            wrap.Children.Add(b);
        }
        Content = wrap;
    }
}
