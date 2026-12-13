using System.Windows;
using System.Windows.Media;
using SmartSidebar.Core;

namespace SmartSidebar.Cards;

/// <summary>Pomodoro: 25 minuti di lavoro e 5 di pausa, con un anello che si consuma.</summary>
public partial class FocusCard : CardBase
{
    // statico: il timer continua anche se la card viene ricreata (es. dopo Personalizza)
    static bool _focusMode = true, _running;
    static DateTime _end;
    static TimeSpan _left = TimeSpan.FromMinutes(25);

    static TimeSpan Total => TimeSpan.FromMinutes(_focusMode ? 25 : 5);

    public FocusCard()
    {
        InitializeComponent();
        Poller.Every(this, TimeSpan.FromSeconds(1), () => 0, _ => Render());
    }

    public void Toggle()
    {
        if (_running) _left = _end - DateTime.Now;
        else _end = DateTime.Now + _left;
        _running = !_running;
        Render();
    }

    void Play_Click(object sender, RoutedEventArgs e) => Toggle();

    void Reset_Click(object sender, RoutedEventArgs e)
    {
        _running = false;
        _left = Total;
        Render();
    }

    void Switch_Click(object sender, RoutedEventArgs e)
    {
        _focusMode = !_focusMode;
        Reset_Click(sender, e);
    }

    void Render()
    {
        if (_running)
        {
            _left = _end - DateTime.Now;
            if (_left <= TimeSpan.Zero)  // finito: si passa da solo alla fase dopo
            {
                _running = false;
                Native.MessageBeep(0x40);
                if (_focusMode) Today.Update(t => t.Pomodori++);
                Toast.Show("Focus", _focusMode ? "Bravo! Ora 5 minuti di pausa" : "Pausa finita, si riparte", Info.Color);
                _focusMode = !_focusMode;
                _left = Total;
            }
        }
        var color = Ui.Brush(_focusMode ? "Coral" : "Mint");
        var secs = (int)Math.Ceiling(Math.Max(0, _left.TotalSeconds));
        Time.Text = $"{secs / 60:00}:{secs % 60:00}";
        ModeText.Text = _focusMode ? "lavoro" : "pausa";
        ModeText.Foreground = Ring.Stroke = color;
        var len = Math.PI * (Ring.ActualWidth - Ring.StrokeThickness) / Ring.StrokeThickness;  // in spessori
        var frac = _left.TotalSeconds / Total.TotalSeconds;
        Ring.StrokeDashArray = frac > 0.002 ? new DoubleCollection { frac * len, len } : new DoubleCollection { 0, len };
        Ring.Visibility = frac > 0.002 ? Visibility.Visible : Visibility.Hidden;
        Play.Content = _running ? "" : "";
        Switch.Content = _focusMode ? "" : "";
        Message.Text = _running
            ? _focusMode ? "Concentrati, ci penso io al tempo ✿" : "Alzati e bevi un sorso d'acqua"
            : _focusMode ? "Premi play per 25 minuti di lavoro" : "Pausa pronta: 5 minuti";
        var done = Today.Get().Pomodori;
        Extra = done > 0 ? $"{done} oggi" : "";
    }
}
