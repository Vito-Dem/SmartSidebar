using System.Runtime.InteropServices;

namespace SmartSidebar.Core;

/// <summary>Chiamate Win32 usate dalle card. Solo API per l'utente: niente admin.</summary>
static class Native
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }

    [DllImport("kernel32.dll")]
    public static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

    [StructLayout(LayoutKind.Sequential)]
    public struct MEMORYSTATUSEX
    {
        public uint Length, MemoryLoad;
        public ulong TotalPhys, AvailPhys, TotalPageFile, AvailPageFile, TotalVirtual, AvailVirtual, AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll")]
    public static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);

    [DllImport("user32.dll")]
    public static extern bool MessageBeep(uint type);

    // ---- porte TCP in ascolto con il processo proprietario

    [DllImport("iphlpapi.dll")]
    static extern uint GetExtendedTcpTable(IntPtr table, ref int size, bool sort, int af, int tableClass, uint reserved);

    /// <summary>(porta, pid) delle connessioni TCP in ascolto, IPv4 e IPv6 (molti dev server usano solo ::1).</summary>
    public static List<(int Port, int Pid)> TcpListeners()
    {
        // MIB_TCPROW_OWNER_PID: state, localAddr, localPort, remoteAddr, remotePort, pid (6 DWORD)
        // MIB_TCP6ROW_OWNER_PID: localAddr[16], scope, localPort, remoteAddr[16], scope, remotePort, state, pid
        var res = Listeners(2 /* AF_INET */, row: 24, port: 8, pid: 20);
        res.AddRange(Listeners(23 /* AF_INET6 */, row: 56, port: 20, pid: 52));
        return res;
    }

    static List<(int Port, int Pid)> Listeners(int family, int row, int port, int pid)
    {
        const int TCP_TABLE_OWNER_PID_LISTENER = 3;
        var size = 0;
        GetExtendedTcpTable(IntPtr.Zero, ref size, false, family, TCP_TABLE_OWNER_PID_LISTENER, 0);
        size += 20 * row;  // qualche porta puo' aprirsi fra le due chiamate
        var buf = Marshal.AllocHGlobal(size);
        try
        {
            if (GetExtendedTcpTable(buf, ref size, false, family, TCP_TABLE_OWNER_PID_LISTENER, 0) != 0) return [];
            var n = Marshal.ReadInt32(buf);
            var res = new List<(int, int)>(n);
            for (var i = 0; i < n; i++)
            {
                var at = buf + 4 + i * row;
                var raw = Marshal.ReadInt32(at + port);
                res.Add((((raw & 0xFF) << 8) | ((raw >> 8) & 0xFF), Marshal.ReadInt32(at + pid)));  // porta in ordine di rete
            }
            return res;
        }
        finally { Marshal.FreeHGlobal(buf); }
    }

    // ---- schermi: luminosita' DDC/CI e rampa gamma

    public delegate bool MonitorEnumProc(IntPtr hMon, IntPtr hdc, ref RECT rc, IntPtr data);

    [DllImport("user32.dll")]
    public static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc proc, IntPtr data);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct MONITORINFOEX
    {
        public int Size;
        public RECT Monitor, Work;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern bool GetMonitorInfo(IntPtr hMon, ref MONITORINFOEX info);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct PHYSICAL_MONITOR
    {
        public IntPtr Handle;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
    }

    [DllImport("dxva2.dll")]
    public static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMon, out uint count);

    [DllImport("dxva2.dll")]
    public static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMon, uint count, [Out] PHYSICAL_MONITOR[] arr);

    [DllImport("dxva2.dll")]
    public static extern bool DestroyPhysicalMonitors(uint count, PHYSICAL_MONITOR[] arr);

    [DllImport("dxva2.dll")]
    public static extern bool GetMonitorBrightness(IntPtr h, out uint min, out uint cur, out uint max);

    [DllImport("dxva2.dll")]
    public static extern bool SetMonitorBrightness(IntPtr h, uint value);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr CreateDC(string driver, string? device, string? output, IntPtr init);

    [DllImport("gdi32.dll")]
    public static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    public static extern bool SetDeviceGammaRamp(IntPtr hdc, ushort[] ramp);

    /// <summary>(handle, nome dispositivo) di ogni schermo collegato.</summary>
    public static List<(IntPtr Handle, string Device)> Monitors()
    {
        var res = new List<(IntPtr, string)>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr h, IntPtr _, ref RECT _, IntPtr _) =>
        {
            var mi = new MONITORINFOEX { Size = Marshal.SizeOf<MONITORINFOEX>() };
            if (GetMonitorInfo(h, ref mi)) res.Add((h, mi.Device));
            return true;
        }, IntPtr.Zero);
        return res;
    }
}
