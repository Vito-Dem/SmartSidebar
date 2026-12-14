using System.Runtime.InteropServices;
using System.Windows.Input;

namespace SmartSidebar.Core;

/// <summary>Scorciatoia valida in tutto Windows, scritta come "Ctrl+Alt+S".</summary>
public record Hotkey(ModifierKeys Modifiers, Key Key)
{
    const uint MOD_NOREPEAT = 0x4000;

    static readonly (ModifierKeys Mod, string Name)[] Names =
        [(ModifierKeys.Control, "Ctrl"), (ModifierKeys.Alt, "Alt"), (ModifierKeys.Shift, "Maiusc"), (ModifierKeys.Windows, "Win")];

    bool IsFunctionKey => Key is >= Key.F1 and <= Key.F24;

    /// <summary>Senza Ctrl, Alt o Win ruberebbe un tasto a tutti i programmi: si accettano solo i tasti funzione.</summary>
    public bool IsValid => (Modifiers & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) != 0 || IsFunctionKey;

    public override string ToString()
    {
        var key = Key is >= Key.D0 and <= Key.D9 ? ((char)('0' + (Key - Key.D0))).ToString() : Key.ToString();
        return string.Join('+', Names.Where(n => Modifiers.HasFlag(n.Mod)).Select(n => n.Name).Append(key));
    }

    /// <summary>Null se il testo e' vuoto (scorciatoia disattivata) o non si capisce.</summary>
    public static Hotkey? Parse(string? text)
    {
        var parts = (text ?? "").Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return null;
        var mods = ModifierKeys.None;
        foreach (var p in parts[..^1])
        {
            var i = Array.FindIndex(Names, n => n.Name.Equals(p, StringComparison.OrdinalIgnoreCase));
            if (i < 0) return null;
            mods |= Names[i].Mod;
        }
        var name = parts[^1] is [>= '0' and <= '9'] digit ? "D" + digit : parts[^1];
        if (char.IsDigit(name[0]) || !Enum.TryParse<Key>(name, ignoreCase: true, out var key) || key == Key.None) return null;
        return new Hotkey(mods, key) is { IsValid: true } h ? h : null;
    }

    public bool Register(IntPtr hwnd, int id) =>
        RegisterHotKey(hwnd, id, (uint)Modifiers | MOD_NOREPEAT, (uint)KeyInterop.VirtualKeyFromKey(Key));

    public static void Unregister(IntPtr hwnd, int id) => UnregisterHotKey(hwnd, id);

    /// <summary>Nessun altro programma la sta usando.</summary>
    public bool IsFree()
    {
        const int Probe = 0x3FFF;
        if (!Register(IntPtr.Zero, Probe)) return false;
        Unregister(IntPtr.Zero, Probe);
        return true;
    }

    // i valori di ModifierKeys coincidono con MOD_ALT, MOD_CONTROL, MOD_SHIFT e MOD_WIN
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
