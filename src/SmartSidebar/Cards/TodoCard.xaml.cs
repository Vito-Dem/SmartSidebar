using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SmartSidebar.Core;

namespace SmartSidebar.Cards;

/// <summary>Cose da fare di oggi: si scrivono in linguaggio naturale, con promemoria all'orario indicato.</summary>
public partial class TodoCard : CardBase
{
    static readonly Todos T = Todos.Instance;
    static bool _showLater;
    long? _editing;

    public TodoCard()
    {
        InitializeComponent();
        Loaded += (_, _) => { T.Changed += Render; Render(); };
        Unloaded += (_, _) => T.Changed -= Render;
        Poller.Every(this, TimeSpan.FromSeconds(20), () => DateTime.Now, now => Remind(T.Due(now)));
    }

    public void FocusInput() => Input.Focus();

    void Input_TextChanged(object sender, TextChangedEventArgs e)
    {
        Hint.Visibility = Input.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        var p = Todos.Parse(Input.Text);
        var what = new[] { p.Star ? "importante" : "", p.ExplicitDay || p.Rep != null ? DayName(p.Day) : "", p.Time ?? "", p.Rep != null ? Todos.RepText(p.Rep) : "" }
                   .Where(s => s.Length > 0).ToList();
        // si vede subito come e' stata capita la frase, prima di premere Invio
        Preview.Text = $"{string.Join(" · ", what)} → {(p.Text.Length > 0 ? p.Text : "…")}";
        Preview.Visibility = what.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    static string DayName(DateOnly d) => (d.DayNumber - DateOnly.FromDateTime(DateTime.Today).DayNumber) switch
    {
        -1 => "ieri", 0 => "oggi", 1 => "domani",
        _ => d.ToString(d.Year == DateTime.Today.Year ? "ddd d MMM" : "ddd d MMM yyyy"),
    };

    void Later_Click(object sender, RoutedEventArgs e) { _showLater = !_showLater; Render(); }

    void Input_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { _editing = null; Input.Clear(); return; }
        if (e.Key != Key.Enter || Input.Text.Trim().Length == 0) return;
        if (_editing is long id) T.Edit(id, Input.Text);
        else T.Add(Input.Text);
        _editing = null;
        Input.Clear();
    }

    void StartEdit(TodoItem t)
    {
        _editing = t.Id;
        Input.Text = Todos.AsText(t);
        Input.CaretIndex = Input.Text.Length;
        Input.Focus();
    }

    void Render()
    {
        var items = T.ForToday();
        List.Children.Clear();
        foreach (var t in items) List.Children.Add(Row(t));
        Empty.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        var open = items.Count(t => !t.Done);
        Extra = open > 0 ? $"{open} da fare" : items.Count > 0 ? "tutto fatto ✓" : "";

        var later = T.Later();
        LaterButton.Visibility = later.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        LaterText.Text = _showLater ? "Nascondi i prossimi giorni" : later.Count == 1 ? "+ 1 nei prossimi giorni" : $"+ {later.Count} nei prossimi giorni";
        LaterList.Visibility = _showLater ? Visibility.Visible : Visibility.Collapsed;
        LaterList.Children.Clear();
        if (_showLater)
            foreach (var t in later) LaterList.Children.Add(Row(t, DayName(Todos.DayOf(t))));

        // fatte, eliminate o spostate da qui: il loro avviso non serve piu'
        foreach (var key in Toast.Keys.Where(k => k.StartsWith(ToastKey)))
            if (T.Get(long.Parse(key[ToastKey.Length..])) is not { Done: false, Reminded: true }) Toast.Dismiss(key);
        Highlight(Toast.Keys.Any(k => k.StartsWith(ToastKey)));
    }

    const string ToastKey = "dafare:";

    FrameworkElement Row(TodoItem t, string day = "")
    {
        var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2), Background = System.Windows.Media.Brushes.Transparent };
        var check = new CheckBox { IsChecked = t.Done, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0), Focusable = false };
        check.Click += (_, _) => T.Toggle(t.Id);
        row.Children.Add(check);
        if (t.Rep != null)
            row.Children.Add(Glyph("", "Sub", Dock.Right, Todos.RepText(t.Rep)));
        if (t.Star)
            row.Children.Add(Glyph("", "Butter", Dock.Right, "importante"));
        var when = $"{day} {t.Time}".Trim();
        if (when.Length > 0)
            row.Children.Add(new Border
            {
                Style = (Style)FindResource("Pill"), Background = Ui.Brush(t.Done ? "Muted" : "Mint"),
                VerticalAlignment = VerticalAlignment.Center, Child = new TextBlock { Text = when },
            });
        var text = new TextBlock
        {
            Text = t.Text, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center,
            Foreground = Ui.Brush(t.Done ? "Muted" : "Text"),
            TextDecorations = t.Done ? TextDecorations.Strikethrough : null,
        };
        row.Children.Add(text);
        row.MouseLeftButtonDown += (_, e) => { if (e.ClickCount == 2) StartEdit(t); };
        row.ContextMenu = Menu(t);
        return row;
    }

    static TextBlock Glyph(string glyph, string color, Dock dock, string tip)
    {
        var g = new TextBlock
        {
            Text = glyph, FontFamily = (System.Windows.Media.FontFamily)Application.Current.Resources["Icons"],
            Foreground = Ui.Brush(color), FontSize = 11, Margin = new Thickness(6, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center, ToolTip = tip,
        };
        DockPanel.SetDock(g, dock);
        return g;
    }

    ContextMenu Menu(TodoItem t)
    {
        var m = new ContextMenu();
        void Add(string label, Action act)
        {
            var i = new MenuItem { Header = label };
            i.Click += (_, _) => act();
            m.Items.Add(i);
        }
        Add("Modifica", () => StartEdit(t));
        Add(t.Star ? "Non importante" : "Importante ★", () => T.SetStar(t.Id, !t.Star));
        if (!t.Done) Add("Sposta a domani", () => T.Tomorrow(t.Id));
        if (t.Rep != null) Add("Non ripetere più", () => T.StopRepeat(t.Id));
        m.Items.Add(new Separator());
        Add("Elimina", () => T.Remove(t.Id));
        return m;
    }

    void Remind(TodoItem? t)
    {
        if (t == null) return;
        T.Reminded(t.Id);
        Native.MessageBeep(0x40);
        var day = Todos.DayOf(t);
        Toast.Show(ToastKey + t.Id, (day == DateOnly.FromDateTime(DateTime.Today) ? "Alle " : DayName(day) + " alle ") + t.Time, t.Text, Info.Color,
                   ("Fatto ✓", () => T.SetDone(t.Id, true)),
                   ("Tra 10 min", () => T.SnoozeMinutes(t.Id, 10)));
        Highlight(true);
    }
}
