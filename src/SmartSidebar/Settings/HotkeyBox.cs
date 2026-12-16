using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SmartSidebar.Core;

namespace SmartSidebar.Settings;

/// <summary>Campo che registra la combinazione premuta; Canc o Backspace la tolgono.</summary>
public class HotkeyBox : TextBox
{
    const string None = "nessuna";

    public Hotkey? Value { get; private set; }

    public HotkeyBox(Hotkey? value)
    {
        Style = (Style)Application.Current.Resources["Input"];
        IsReadOnly = true;
        Cursor = Cursors.Hand;
        ToolTip = "Clicca e premi la nuova combinazione. Canc per toglierla.";
        GotKeyboardFocus += (_, _) => Text = "premi i tasti…";
        LostKeyboardFocus += (_, _) => Show();
        Set(value);
    }

    void Show() => Text = Value?.ToString() ?? None;

    void Set(Hotkey? value) { Value = value; Show(); }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;  // con Alt premuto il tasto vero sta in SystemKey
        var mods = Keyboard.Modifiers;
        if (Keyboard.IsKeyDown(Key.LWin) || Keyboard.IsKeyDown(Key.RWin)) mods |= ModifierKeys.Windows;
        if (key == Key.Tab && (mods & ~ModifierKeys.Shift) == 0) return;  // per passare al campo dopo
        e.Handled = true;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift
            or Key.LWin or Key.RWin or Key.ImeProcessed or Key.DeadCharProcessed or Key.None) return;
        if (mods == ModifierKeys.None && key == Key.Escape) { Show(); return; }
        if (mods == ModifierKeys.None && key is Key.Delete or Key.Back) { Set(null); return; }
        var h = new Hotkey(mods, key);
        if (h.IsValid) Set(h);
        else Text = "serve anche Ctrl, Alt o Win";
    }
}
