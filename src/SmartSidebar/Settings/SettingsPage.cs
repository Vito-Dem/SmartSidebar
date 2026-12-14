using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using SmartSidebar.Core;

namespace SmartSidebar.Settings;

/// <summary>Una voce delle impostazioni: i campi di una sola funzione, piu' i mattoni per costruirli.</summary>
public abstract class SettingsPage(Config cfg) : StackPanel
{
    protected readonly Config Cfg = cfg;

    /// <summary>Riporta i campi nella configurazione; torna il testo dell'errore, o null se va tutto bene.</summary>
    public virtual string? Apply() => null;

    protected static T Res<T>(string key) => (T)Application.Current.Resources[key];

    protected static TextBlock Label(string text) =>
        new() { Text = text, Foreground = Ui.Brush("Sub"), Margin = new Thickness(0, 10, 0, 4), TextWrapping = TextWrapping.Wrap };

    protected static TextBlock Note(string text) =>
        new() { Text = text, Foreground = Ui.Brush("Sub"), FontSize = 11, Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap };

    protected static TextBox Input(string value) => new() { Text = value, Style = Res<Style>("Input") };

    protected static ComboBox Combo(IEnumerable<string> items, int selected) =>
        new() { ItemsSource = items.ToList(), SelectedIndex = selected, Style = Res<Style>("Pick") };

    protected static Button Chip(string text, string color, Action click)
    {
        var b = new Button
        {
            Content = text, Style = Res<Style>("Chip"), Background = Ui.Brush(color), Padding = new Thickness(12, 6, 12, 6),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        if (color == "Field") b.Foreground = Ui.Brush("Text");
        b.Click += (_, _) => click();
        return b;
    }

    protected static Button Icon(string glyph, string tip, Action click)
    {
        var b = new Button { Content = glyph, Style = Res<Style>("Round"), ToolTip = tip, Margin = new Thickness(6, 0, 0, 0) };
        b.Click += (_, _) => click();
        return b;
    }

    protected static CheckBox Check(string text, bool on) =>
        new() { Content = text, IsChecked = on, Foreground = Ui.Brush("Text"), Margin = new Thickness(0, 14, 0, 0), VerticalContentAlignment = VerticalAlignment.Center };

    /// <summary>Etichetta sopra, campo sotto.</summary>
    protected static StackPanel Field(string label, FrameworkElement input)
    {
        var s = new StackPanel();
        s.Children.Add(Label(label));
        s.Children.Add(input);
        return s;
    }

    /// <summary>Elementi affiancati; larghezze in proporzione (0 = quanto basta).</summary>
    protected static Grid Columns(double[] widths, params FrameworkElement[] items)
    {
        var g = new Grid();
        for (var i = 0; i < items.Length; i++)
        {
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = widths[i] > 0 ? new GridLength(widths[i], GridUnitType.Star) : GridLength.Auto });
            if (i > 0 && items[i] is not Button) items[i].Margin = new Thickness(8, 0, 0, 0);
            Grid.SetColumn(items[i], i);
            g.Children.Add(items[i]);
        }
        return g;
    }

    protected void Add(params UIElement[] items)
    {
        foreach (var i in items) Children.Add(i);
    }

    /// <summary>Campo per una cartella, con il pulsante per sceglierla.</summary>
    protected TextBox AddFolder(string label, string value)
    {
        var box = Input(value);
        Add(Label(label), Columns([1, 0], box, Icon("", "Scegli la cartella", () =>
        {
            var d = new OpenFolderDialog { Title = label };
            if (Directory.Exists(Config.Expand(box.Text))) d.InitialDirectory = Config.Expand(box.Text);
            if (d.ShowDialog(Window.GetWindow(this)) == true) box.Text = d.FolderName;
        })));
        return box;
    }

    protected static bool Number(TextBox box, int min, int max, out int value) =>
        int.TryParse(box.Text.Trim(), out value) && value >= min && value <= max;
}
