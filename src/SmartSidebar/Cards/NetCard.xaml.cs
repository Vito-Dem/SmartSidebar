using SmartSidebar.Core;

namespace SmartSidebar.Cards;

/// <summary>Velocita' di download e upload di tutte le schede di rete, con l'andamento del download.</summary>
public partial class NetCard : CardBase
{
    const int Slots = 40;
    readonly NetMeter _meter = new();
    readonly List<double> _hist = [];

    public NetCard()
    {
        InitializeComponent();
        Poller.Every(this, TimeSpan.FromSeconds(3), _meter.Read, Render);
    }

    void Render(NetStats n)
    {
        Down.Text = "↓ " + Ui.Rate(n.Down);
        Up.Text = "↑ " + Ui.Rate(n.Up);
        _hist.Add(n.Down);
        if (_hist.Count > Slots) _hist.RemoveAt(0);
        Ui.Spark(History, _hist, Math.Max(_hist.Max(), 50_000), Slots);
    }
}
