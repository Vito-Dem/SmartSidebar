using SmartSidebar.Core;

namespace SmartSidebar.Cards;

/// <summary>CPU, RAM e disco di sistema, con l'andamento della CPU.</summary>
public partial class PcCard : CardBase
{
    const int Slots = 60;  // 2 minuti a una lettura ogni 2 secondi
    readonly CpuMeter _meter = new();
    readonly List<double> _hist = [];

    public PcCard()
    {
        InitializeComponent();
        Poller.Every(this, TimeSpan.FromSeconds(2), _meter.Read, Render);
    }

    void Render(SystemStats s)
    {
        Cpu.Value = s.Cpu;
        CpuText.Text = $"{s.Cpu:0}%";
        Mem.Value = s.MemPct;
        MemText.Text = $"{s.MemUsedGb:0.0}/{s.MemTotGb:0} GB";
        Disk.Value = s.DiskPct;
        DiskText.Text = $"{s.DiskFreeGb:0} GB liberi";
        _hist.Add(s.Cpu);
        if (_hist.Count > Slots) _hist.RemoveAt(0);
        Ui.Spark(History, _hist, 100, Slots);
        Extra = s.Cpu > 85 ? "sotto sforzo" : "";
    }
}
