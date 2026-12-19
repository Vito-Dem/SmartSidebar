using System.Runtime.InteropServices;

namespace SmartSidebar.Core;

/// <summary>Uno schermo collegato: rettangoli in pixel fisici, nome dispositivo (\\.\DISPLAY2) e scala (1 = 100%).</summary>
record Screen(string Device, Native.RECT Bounds, Native.RECT Work, bool Primary, double Scale)
{
    /// <summary>Il numero che Windows da' allo schermo (\\.\DISPLAY2 -> 2).</summary>
    public int Number => int.TryParse(new string(Device.Where(char.IsDigit).ToArray()), out var n) ? n : 0;
}

/// <summary>Gli schermi collegati e quello scelto per la barra.</summary>
static class Screens
{
    const int MONITORINFOF_PRIMARY = 1, MDT_EFFECTIVE_DPI = 0;

    [DllImport("shcore.dll")]
    static extern int GetDpiForMonitor(IntPtr hMon, int type, out uint dpiX, out uint dpiY);

    public static List<Screen> All()
    {
        var res = new List<Screen>();
        Native.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr h, IntPtr _, ref Native.RECT _, IntPtr _) =>
        {
            var mi = new Native.MONITORINFOEX { Size = Marshal.SizeOf<Native.MONITORINFOEX>() };
            // la DPI torna gia' adattata a come il processo gestisce le scale, come i rettangoli
            var scale = GetDpiForMonitor(h, MDT_EFFECTIVE_DPI, out var dpi, out _) == 0 ? dpi / 96.0 : 1;
            if (Native.GetMonitorInfo(h, ref mi)) res.Add(new(mi.Device, mi.Monitor, mi.Work, (mi.Flags & MONITORINFOF_PRIMARY) != 0, scale));
            return true;
        }, IntPtr.Zero);
        return res.OrderBy(s => s.Number).ToList();
    }

    /// <summary>Lo schermo scelto; se non c'e' (scollegato, o mai scelto) il principale.</summary>
    public static Screen Pick(IReadOnlyList<Screen> all, string device) =>
        all.FirstOrDefault(s => device.Length > 0 && s.Device == device) ?? all.FirstOrDefault(s => s.Primary) ?? all[0];

    public static Screen Chosen() => Pick(All(), Config.Current.Screen);

    /// <summary>«Schermo 2 · a destra · 2560×1440»: dove sta rispetto al principale, come in Impostazioni di Windows.</summary>
    public static string Label(Screen s, Screen primary)
    {
        var b = s.Bounds;
        var p = primary.Bounds;
        var where = s.Primary ? "principale"
            : b.Left >= p.Right ? "a destra"
            : b.Right <= p.Left ? "a sinistra"
            : b.Top >= p.Bottom ? "sotto"
            : b.Bottom <= p.Top ? "sopra"
            : "";
        var parts = new[] { $"Schermo {s.Number}", where, $"{b.Right - b.Left}×{b.Bottom - b.Top}" };
        return string.Join(" · ", parts.Where(x => x.Length > 0));
    }
}
