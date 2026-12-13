using System.Windows;
using System.Windows.Controls;
using SmartSidebar.Core;

namespace SmartSidebar.Cards;

/// <summary>Ultime mail notificate dal nuovo Outlook; tasto destro per farne una cosa da fare.</summary>
public partial class MailCard : CardBase
{
    public MailCard()
    {
        InitializeComponent();
        Poller.Every(this, TimeSpan.FromSeconds(20), Mail.Read, Render);
    }

    void Open_Click(object sender, RoutedEventArgs e) => Mail.OpenOutlook();
    void Write_Click(object sender, RoutedEventArgs e) => Ui.Open("mailto:");

    void Render(MailFeed m)
    {
        Extra = m.Today > 0 ? $"{m.Today} oggi" : "";
        Closed.Visibility = m.Running ? Visibility.Collapsed : Visibility.Visible;
        Empty.Visibility = m.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        List.Children.Clear();
        foreach (var item in m.Items.Take(4)) List.Children.Add(Row(item));
    }

    Button Row(MailItem item)
    {
        var avatar = new Border
        {
            Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Background = Ui.ColorFor(item.Sender),
            Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Top,
            Child = new TextBlock
            {
                Text = item.Sender.Length > 0 ? item.Sender[..1].ToUpper() : "?", FontWeight = FontWeights.Bold,
                Foreground = Ui.Brush("Ink"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            },
        };
        var ago = new TextBlock { Text = Ui.Ago(item.Time), Style = (Style)FindResource("Small"), Margin = new Thickness(6, 0, 0, 0) };
        DockPanel.SetDock(ago, Dock.Right);
        var text = new StackPanel();
        text.Children.Add(new TextBlock { Text = item.Sender, Style = (Style)FindResource("Bold") });
        text.Children.Add(new TextBlock { Text = item.Subject.Length > 0 ? item.Subject : "(senza oggetto)", Style = (Style)FindResource("Small") });
        var dock = new DockPanel();
        dock.Children.Add(avatar);
        dock.Children.Add(ago);
        dock.Children.Add(text);
        var row = new Button { Style = (Style)FindResource("RowButton"), Content = dock, ContextMenu = Menu(item) };
        row.Click += (_, _) => Mail.OpenOutlook();
        return row;
    }

    ContextMenu Menu(MailItem item)
    {
        var subj = item.Subject.Trim();
        if (subj.Length == 0) subj = "(senza oggetto)";
        if (subj.Length > 70) subj = subj[..69] + "…";
        var text = $"Rispondere a {item.Sender}: {subj}";
        var m = new ContextMenu();
        foreach (var (label, prefix) in new[] { ("Aggiungi a Da fare", ""), ("Aggiungi a Da fare, importante ★", "! "), ("Aggiungi a Da fare per domani", "domani ") })
        {
            var mi = new MenuItem { Header = label };
            mi.Click += (_, _) => { if (Todos.Instance.Add(prefix + text) != null) Extra = "aggiunta a Da fare ✓"; };
            m.Items.Add(mi);
        }
        m.Items.Add(new Separator());
        var open = new MenuItem { Header = "Apri Outlook" };
        open.Click += (_, _) => Mail.OpenOutlook();
        m.Items.Add(open);
        return m;
    }
}
