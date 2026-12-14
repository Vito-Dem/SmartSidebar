using System.Windows;
using System.Windows.Controls;
using SmartSidebar.Core;

namespace SmartSidebar.Cards;

/// <summary>Ultime mail di tutti gli account; clic per aprirle, tasto destro per farne una cosa da fare.</summary>
public partial class MailCard : CardBase
{
    static List<MailAccount> Accounts => Config.Current.Mail.Accounts;

    public MailCard()
    {
        InitializeComponent();
        if (Accounts.Count == 0)
        {
            Empty.Text = "Nessun account di posta.";
            AddButton("Aggiungi un account", "Sky", () => OpenSettings());
            return;
        }
        foreach (var a in Accounts.Where(a => Mail.IsWebUrl(a.WebUrl)))
            AddButton(Accounts.Count == 1 ? "Apri la posta" : a.Label(), "Sky", () => Mail.OpenWeb(a));
        AddButton("Scrivi", "Lilac", () => Ui.Open("mailto:"));
        Show(Mail.Last(), loading: true);
        Poller.Every(this, TimeSpan.FromMinutes(Math.Clamp(Config.Current.Mail.EveryMin, 1, 120)), Mail.Read, m => Show(m));
    }

    void AddButton(string text, string color, Action click)
    {
        var b = new Button
        {
            Style = (Style)FindResource("Chip"), Background = Ui.Brush(color), Margin = new Thickness(0, 0, 5, 5),
            Content = new TextBlock { Text = text, MaxWidth = 150, TextTrimming = TextTrimming.CharacterEllipsis },
        };
        b.Click += (_, _) => click();
        Buttons.Children.Add(b);
    }

    void Show(MailFeed m, bool loading = false)
    {
        Useful = Smart.HasNews(m);
        Extra = m.Unread > 0 ? $"{m.Unread} da leggere" : "";
        List.Children.Clear();
        foreach (var item in m.Items) List.Children.Add(Row(item));
        Empty.Text = loading ? "Controllo la posta…" : Config.Current.Mail.OnlyUnread ? "Niente da leggere ✿" : "Nessuna mail.";
        Empty.Visibility = m.Items.Count == 0 && m.Errors.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Errors.Children.Clear();
        foreach (var (account, error) in m.Errors)
            Errors.Children.Add(new TextBlock
            {
                Text = $"{account}: {error}", Style = (Style)FindResource("Small"), Foreground = Ui.Brush("Coral"),
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0),
            });
    }

    static void Open(MailItem item)
    {
        if (Accounts.FirstOrDefault(a => a.Id == item.AccountId) is { } a) Mail.OpenWeb(a, item.MessageId);
    }

    Button Row(MailItem item)
    {
        var avatar = new Border
        {
            Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Background = Ui.ColorFor(item.Sender),
            Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Top, Opacity = item.Unread ? 1 : 0.5,
            Child = new TextBlock
            {
                Text = item.Sender.Length > 0 ? item.Sender[..1].ToUpper() : "?", FontWeight = FontWeights.Bold,
                Foreground = Ui.Brush("Ink"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            },
        };
        var right = new StackPanel { Margin = new Thickness(6, 0, 0, 0) };
        right.Children.Add(new TextBlock { Text = Ui.Ago(item.Time), Style = (Style)FindResource("Small"), HorizontalAlignment = HorizontalAlignment.Right });
        if (Accounts.Count > 1)
            right.Children.Add(new TextBlock
            {
                Text = item.Account, Style = (Style)FindResource("Small"), Foreground = Ui.ColorFor(item.Account), MaxWidth = 70,
                HorizontalAlignment = HorizontalAlignment.Right,
            });
        DockPanel.SetDock(right, Dock.Right);
        var text = new StackPanel();
        text.Children.Add(new TextBlock
        {
            Text = item.Sender.Length > 0 ? item.Sender : "(sconosciuto)", TextTrimming = TextTrimming.CharacterEllipsis,
            FontWeight = item.Unread ? FontWeights.SemiBold : FontWeights.Normal, Foreground = Ui.Brush(item.Unread ? "Text" : "Sub"),
        });
        text.Children.Add(new TextBlock { Text = Subject(item), Style = (Style)FindResource("Small") });
        var dock = new DockPanel();
        dock.Children.Add(avatar);
        dock.Children.Add(right);
        dock.Children.Add(text);
        var row = new Button { Style = (Style)FindResource("RowButton"), Content = dock, ContextMenu = Menu(item), ToolTip = $"{item.Sender}\n{Subject(item)}\n{item.Account}" };
        row.Click += (_, _) => Open(item);
        return row;
    }

    static string Subject(MailItem item) => item.Subject.Length > 0 ? item.Subject : "(senza oggetto)";

    ContextMenu Menu(MailItem item)
    {
        var subj = Subject(item);
        if (subj.Length > 70) subj = subj[..69] + "…";
        var text = $"Rispondere a {item.Sender}: {subj}";
        var m = new ContextMenu();
        foreach (var (label, star, days) in new[] { ("Aggiungi a Da fare", false, 0), ("Aggiungi a Da fare, importante ★", true, 0), ("Aggiungi a Da fare per domani", false, 1) })
        {
            var mi = new MenuItem { Header = label };
            mi.Click += (_, _) => { Todos.Instance.AddPlain(text, star, days); Extra = "aggiunta a Da fare ✓"; };
            m.Items.Add(mi);
        }
        if (Accounts.FirstOrDefault(a => a.Id == item.AccountId) is { } acc && Mail.IsWebUrl(acc.WebUrl))
        {
            m.Items.Add(new Separator());
            var open = new MenuItem { Header = "Apri" };
            open.Click += (_, _) => Open(item);
            m.Items.Add(open);
        }
        return m;
    }
}
