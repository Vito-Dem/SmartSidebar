using System.Management;

namespace SmartSidebar.Core;

/// <summary>
/// Luminosita' (DDC/CI per i monitor esterni, WMI per lo schermo del portatile) e luce calda con la rampa gamma.
/// DDC e WMI sono lenti: chiamarli fuori dal thread dell'interfaccia.
/// </summary>
static class Display
{
    static bool? _hasWmi;

    /// <summary>Luce calda attuale, 0 = colori normali.</summary>
    public static int Warm { get; private set; }

    public static List<(string Name, int Pct)> ReadBrightness()
    {
        var res = new List<(string, int)>();
        ForEachPhysical(pm =>
        {
            if (Native.GetMonitorBrightness(pm.Handle, out var lo, out var cur, out var hi))
                res.Add((string.IsNullOrWhiteSpace(pm.Description) ? "Monitor" : pm.Description,
                         (int)Math.Round((cur - lo) * 100.0 / Math.Max(1, hi - lo))));
        });
        if (_hasWmi != false)
        {
            try
            {
                using var s = new ManagementObjectSearcher(@"root\wmi", "SELECT CurrentBrightness FROM WmiMonitorBrightness");
                var first = s.Get().Cast<ManagementObject>().FirstOrDefault();
                _hasWmi = first != null;
                if (first != null) res.Add(("Schermo del portatile", Convert.ToInt32(first["CurrentBrightness"])));
            }
            catch (ManagementException) { _hasWmi = false; }  // PC fisso: non si richiede piu'
        }
        return res;
    }

    public static void SetBrightness(int pct)
    {
        pct = Math.Clamp(pct, 0, 100);
        ForEachPhysical(pm =>
        {
            if (Native.GetMonitorBrightness(pm.Handle, out var lo, out _, out var hi))
                Native.SetMonitorBrightness(pm.Handle, lo + (uint)Math.Round((hi - lo) * pct / 100.0));
        });
        if (_hasWmi == true)
        {
            using var s = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM WmiMonitorBrightnessMethods");
            foreach (ManagementObject o in s.Get())
                o.InvokeMethod("WmiSetBrightness", [1u, (byte)pct]);
        }
    }

    /// <summary>0 = colori normali, 100 = molto calda (meno blu). False se nessuno schermo la accetta.</summary>
    public static bool SetWarm(int pct)
    {
        var w = Math.Clamp(pct, 0, 100) / 100.0;
        double[] gains = [1.0, 1.0 - 0.28 * w, 1.0 - 0.6 * w];
        var ramp = new ushort[768];
        for (var ch = 0; ch < 3; ch++)
            for (var i = 0; i < 256; i++)
                ramp[ch * 256 + i] = (ushort)Math.Min(65535, (int)(i * 257 * gains[ch]));
        var ok = false;
        foreach (var (_, device) in Native.Monitors())
        {
            var hdc = Native.CreateDC(device, null, null, IntPtr.Zero);
            if (hdc == IntPtr.Zero) continue;
            ok |= Native.SetDeviceGammaRamp(hdc, ramp);
            Native.DeleteDC(hdc);
        }
        Warm = ok ? pct : 0;
        return ok;
    }

    static void ForEachPhysical(Action<Native.PHYSICAL_MONITOR> act)
    {
        foreach (var (h, _) in Native.Monitors())
        {
            if (!Native.GetNumberOfPhysicalMonitorsFromHMONITOR(h, out var n) || n == 0) continue;
            var arr = new Native.PHYSICAL_MONITOR[n];
            if (!Native.GetPhysicalMonitorsFromHMONITOR(h, n, arr)) continue;
            try { foreach (var pm in arr) act(pm); }
            finally { Native.DestroyPhysicalMonitors(n, arr); }
        }
    }
}
