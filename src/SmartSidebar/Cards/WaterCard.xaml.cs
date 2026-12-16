using System.Globalization;
using System.Windows;
using SmartSidebar.Core;

namespace SmartSidebar.Cards;

/// <summary>Bottiglia del giorno che si svuota sorso dopo sorso, con promemoria quando e' ora di bere.</summary>
public partial class WaterCard : CardBase
{
    static readonly DateTime Started = DateTime.Now;  // inizio della giornata di lavoro: avvio della barra
    // statici: cambiare le impostazioni ricrea la card, ma non deve ripetere l'avviso
    static DateTime? _snoozeUntil;
    static DateTime? _remindedFor;  // il sorso gia' ricordato: quello dopo (o di domani) avvisa di nuovo

    public WaterCard()
    {
        InitializeComponent();
        Poller.Every(this, TimeSpan.FromSeconds(20), () => DateTime.Now, Render);
    }

    static WaterSettings S => Config.Current.Water;
    static int Goal => Math.Max(250, (int)Math.Round(S.Liters * 1000));
    static int SipMl => Math.Max(10, S.SipMl);
    static int Drunk => Today.Get().WaterMl;

    static TimeSpan Hhmm(string s, TimeSpan def) =>
        TimeSpan.TryParseExact(s, @"h\:mm", CultureInfo.InvariantCulture, out var t) ? t : def;

    public void Drink()
    {
        Today.Update(t => { t.WaterMl += SipMl; t.LastDrink = DateTime.Now; });
        _snoozeUntil = null;
        Toast.Dismiss("acqua");
        Render(DateTime.Now);
    }

    void Sip_Click(object sender, RoutedEventArgs e) => Drink();

    void Undo_Click(object sender, RoutedEventArgs e)
    {
        Today.Update(t => t.WaterMl = Math.Max(0, t.WaterMl - SipMl));
        Render(DateTime.Now);
    }

    void Later()
    {
        _snoozeUntil = DateTime.Now.AddMinutes(10);
        Render(DateTime.Now);
    }

    /// <summary>Quando tocca il prossimo sorso; null se oggi i promemoria sono finiti.</summary>
    DateTime? NextDue(DateTime now)
    {
        var start = now.Date + Hhmm(S.From, new TimeSpan(8, 30, 0));
        var end = now.Date + Hhmm(S.To, new TimeSpan(19, 30, 0));
        var last = Today.Get().LastDrink ?? (Started > start ? Started : start);
        var due = last.AddMinutes(Math.Max(5, S.EveryMin));
        if (due < start) due = start;
        if (_snoozeUntil is DateTime sn && sn > due) due = sn;
        return due <= end && Drunk < Goal ? due : null;
    }

    void Render(DateTime now)
    {
        int goal = Goal, ml = Drunk, sip = SipMl, rest = Math.Max(0, goal - ml);
        var due = NextDue(now);
        var thirsty = due is DateTime d && now >= d;
        Useful = due != null && now.TimeOfDay >= Hhmm(S.From, new TimeSpan(8, 30, 0));
        Big.Text = $"{Ui.Liters(ml)} di {Ui.Liters(goal)}";
        Left.Text = rest > 0 ? $"Nella bottiglia {Ui.Liters(rest)} · circa {(rest + sip - 1) / sip} sorsi"
                             : $"Hai bevuto tutta la bottiglia da {Ui.Liters(goal)}";
        Status.Text = ml >= goal ? "Bottiglia finita, ottimo lavoro ✿"
                    : due == null ? "Promemoria in pausa fino a domani"
                    : thirsty ? "È ora di un sorso d'acqua!"
                    : (due.Value - now).TotalMinutes < 60 ? $"Prossimo sorso tra {(int)(due.Value - now).TotalMinutes + 1} min"
                    : $"Prossimo sorso alle {due.Value:HH:mm}";
        Status.Foreground = Ui.Brush(thirsty ? "Sky" : "Sub");
        Sip.Content = $"+ sorso ({sip} ml)";
        Extra = $"{Math.Min(100, ml * 100 / goal)}%";
        Level.Height = Bottle.Height * rest / goal;
        Highlight(thirsty);
        if (!thirsty) Toast.Dismiss("acqua");
        else if (_remindedFor != due)
        {
            _remindedFor = due;
            Toast.Show("acqua", "Acqua", "È ora di un sorso d'acqua", Info.Color, ("Bevuto ✓", Drink), ("Tra 10 min", Later));
        }
    }
}
