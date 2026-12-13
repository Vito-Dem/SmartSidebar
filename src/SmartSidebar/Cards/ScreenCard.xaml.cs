using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using SmartSidebar.Core;

namespace SmartSidebar.Cards;

/// <summary>Volume, luminosita' di tutti gli schermi e luce calda per la sera.</summary>
public partial class ScreenCard : CardBase
{
    readonly DispatcherTimer _brightDelay = new() { Interval = TimeSpan.FromMilliseconds(350) };
    bool _updating;   // valori messi dal codice: non rimandarli a Windows
    int _lastWarm = 40;

    public ScreenCard()
    {
        InitializeComponent();
        _brightDelay.Tick += (_, _) =>
        {
            _brightDelay.Stop();
            var v = (int)Bright.Value;
            Task.Run(() => Display.SetBrightness(v)).ContinueWith(t => Store.Log("luminosità: " + t.Exception?.InnerException?.Message),
                                                                  TaskContinuationOptions.OnlyOnFaulted);
        };
        Set(() => Warm.Value = Display.Warm);
        WarmText.Text = $"{Display.Warm}%";
        Poller.Every(this, TimeSpan.FromSeconds(2), Audio.Get, RenderVolume);
        Poller.Every(this, TimeSpan.FromMinutes(2), Display.ReadBrightness, RenderBrightness);
        // Windows a volte rimette i colori normali (risveglio, cambio schermo)
        Poller.Every(this, TimeSpan.FromMinutes(1), () => Display.Warm > 0 && Display.SetWarm(Display.Warm), _ => { });
    }

    void Set(Action a)
    {
        _updating = true;
        try { a(); } finally { _updating = false; }
    }

    void RenderVolume((int Volume, bool Mute) v)
    {
        if (!Volume.IsMouseCaptureWithin) Set(() => Volume.Value = v.Volume);
        VolText.Text = $"{v.Volume}%";
        Mute.Content = v.Mute ? "" : "";
        Mute.Background = Ui.Brush(v.Mute ? "Coral" : "Field");
        Extra = v.Mute ? "muto" : "";
    }

    void RenderBrightness(List<(string Name, int Pct)> screens)
    {
        BrightRow.Visibility = screens.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (screens.Count == 0) return;
        var avg = (int)screens.Average(s => s.Pct);
        if (!Bright.IsMouseCaptureWithin && !_brightDelay.IsEnabled) Set(() => Bright.Value = avg);
        BrightText.Text = $"{(int)Bright.Value}%";
        BrightRow.ToolTip = string.Join("\n", screens.Select(s => $"{s.Name}: {s.Pct}%"));
    }

    // ---- volume

    public void VolumeStep(int d) => Run(() => Audio.SetVolume(Audio.Get().Volume + d));
    public void ToggleMute() => Run(() => Audio.SetMute(!Audio.Get().Mute));
    void Mute_Click(object sender, RoutedEventArgs e) => ToggleMute();

    void Volume_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_updating) return;
        VolText.Text = $"{(int)e.NewValue}%";
        Run(() => Audio.SetVolume((int)e.NewValue), refresh: false);
    }

    void Run(Action a, bool refresh = true)
    {
        try { a(); if (refresh) RenderVolume(Audio.Get()); }
        catch (Exception ex) { Store.Log("audio: " + ex.Message); }
    }

    // ---- luminosita'

    public void BrightStep(int d)
    {
        if (BrightRow.Visibility != Visibility.Visible) return;
        Bright.Value = Math.Clamp(Bright.Value + d, 0, 100);
    }

    void Bright_Click(object sender, RoutedEventArgs e) => BrightStep(10);
    void Bright_RightClick(object sender, MouseButtonEventArgs e) { BrightStep(-10); e.Handled = true; }

    void Bright_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        BrightText.Text = $"{(int)e.NewValue}%";
        if (_updating) return;
        _brightDelay.Stop();  // DDC e' lento: si manda solo il valore finale
        _brightDelay.Start();
    }

    // ---- luce calda

    public void ToggleWarm() => Warm.Value = Warm.Value > 0 ? 0 : _lastWarm;
    void Warm_Click(object sender, RoutedEventArgs e) => ToggleWarm();

    void Warm_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        var v = (int)e.NewValue;
        WarmText.Text = $"{v}%";
        WarmButton.Background = Ui.Brush(v > 0 ? "Peach" : "Field");
        if (_updating) return;
        if (v > 0) _lastWarm = v;
        var ok = Display.SetWarm(v);
        Note.Text = "Questo schermo non accetta la luce calda: prova la Luce notturna di Windows.";
        Note.Visibility = ok || v == 0 ? Visibility.Collapsed : Visibility.Visible;
    }
}
