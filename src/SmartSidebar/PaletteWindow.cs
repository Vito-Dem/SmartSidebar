using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SmartSidebar.Core;

namespace SmartSidebar;

public record PaletteItem(string Title, string Sub, Action Run);

/// <summary>Comandi veloci (Ctrl+Alt+J): scrivi qualche lettera, frecce per scegliere, Invio per eseguire.</summary>
public class PaletteWindow : Window
{
    readonly List<PaletteItem> _items;
    readonly TextBox _query;
    readonly ListBox _list = new();
    bool _closing;

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        _closing = true;
        base.OnClosing(e);
    }

    public PaletteWindow(List<PaletteItem> items)
    {
        _items = items;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        Width = 560;
        Height = 440;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = (FontFamily)Application.Current.Resources["UiFont"];

        _query = new TextBox { Style = (Style)Application.Current.Resources["Input"], FontSize = 15, Margin = new Thickness(0, 10, 0, 10) };
        _query.TextChanged += (_, _) => Filter();
        _query.PreviewKeyDown += Query_KeyDown;

        _list.Background = Brushes.Transparent;
        _list.BorderThickness = new Thickness(0);
        _list.Foreground = Ui.Brush("Text");
        _list.MouseDoubleClick += (_, _) => Run();
        ScrollViewer.SetHorizontalScrollBarVisibility(_list, ScrollBarVisibility.Disabled);

        var root = new DockPanel();
        var title = new TextBlock { Text = "Cosa vuoi fare? ✿", Foreground = Ui.Brush("Lilac"), FontSize = 16, FontWeight = FontWeights.SemiBold };
        var help = new TextBlock { Text = "Invio esegue · ↑↓ scorre · Esc chiude", Foreground = Ui.Brush("Muted"), FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) };
        DockPanel.SetDock(title, Dock.Top);
        DockPanel.SetDock(_query, Dock.Top);
        DockPanel.SetDock(help, Dock.Bottom);
        root.Children.Add(title);
        root.Children.Add(_query);
        root.Children.Add(help);
        root.Children.Add(_list);
        Content = new Border
        {
            Background = Ui.Brush("CardBg"), BorderBrush = Ui.Brush("Lilac"), BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(18), Padding = new Thickness(18, 14, 18, 10), Child = root,
        };
        Deactivated += (_, _) => { if (!_closing) Close(); };  // clic altrove: si chiude
        Loaded += (_, _) => { Activate(); _query.Focus(); };
        Filter();
    }

    void Filter()
    {
        var words = _query.Text.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        _list.Items.Clear();
        foreach (var it in _items.Where(i => words.All((i.Title + " " + i.Sub).ToLowerInvariant().Contains)))
        {
            var row = new DockPanel { Tag = it, Margin = new Thickness(2, 3, 2, 3) };
            var sub = new TextBlock { Text = it.Sub, Foreground = Ui.Brush("Sub"), FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(sub, Dock.Right);
            row.Children.Add(sub);
            row.Children.Add(new TextBlock { Text = it.Title, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis });
            _list.Items.Add(new ListBoxItem { Content = row, HorizontalContentAlignment = HorizontalAlignment.Stretch });
        }
        _list.SelectedIndex = _list.Items.Count > 0 ? 0 : -1;
    }

    void Query_KeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape: if (!_closing) Close(); break;
            case Key.Enter: Run(); break;
            case Key.Down or Key.Up when _list.Items.Count > 0:
                _list.SelectedIndex = Math.Clamp(_list.SelectedIndex + (e.Key == Key.Down ? 1 : -1), 0, _list.Items.Count - 1);
                _list.ScrollIntoView(_list.SelectedItem);
                break;
            default: return;
        }
        e.Handled = true;
    }

    void Run()
    {
        if (_closing || _list.SelectedItem is not ListBoxItem { Content: FrameworkElement { Tag: PaletteItem it } }) return;
        Close();
        try { it.Run(); }
        catch (Exception ex) { Store.Log($"comando {it.Title}: {ex.Message}"); }
    }
}
