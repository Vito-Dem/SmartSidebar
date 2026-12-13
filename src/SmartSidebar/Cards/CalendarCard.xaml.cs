using System.Windows;
using System.Windows.Controls;
using SmartSidebar.Core;

namespace SmartSidebar.Cards;

/// <summary>Il mese corrente con oggi evidenziato.</summary>
public partial class CalendarCard : CardBase
{
    DateTime _shown;

    public CalendarCard()
    {
        InitializeComponent();
        Poller.Every(this, TimeSpan.FromMinutes(1), () => DateTime.Today, Render);
    }

    void Render(DateTime today)
    {
        if (today == _shown) return;
        _shown = today;
        Month.Text = today.ToString("MMMM yyyy");
        Extra = Todos.Giorni[((int)today.DayOfWeek + 6) % 7];
        Days.Children.Clear();
        foreach (var d in new[] { "L", "M", "M", "G", "V", "S", "D" })
            Days.Children.Add(new TextBlock { Text = d, Style = (Style)FindResource("Small"), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 4) });
        var first = new DateTime(today.Year, today.Month, 1);
        for (var i = 0; i < ((int)first.DayOfWeek + 6) % 7; i++) Days.Children.Add(new Border());
        for (var day = 1; day <= DateTime.DaysInMonth(today.Year, today.Month); day++)
        {
            var isToday = day == today.Day;
            var weekend = new DateTime(today.Year, today.Month, day).DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            Days.Children.Add(new Border
            {
                Width = 26, Height = 26, CornerRadius = new CornerRadius(13),
                Background = isToday ? Accent : null,
                Child = new TextBlock
                {
                    Text = day.ToString(), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                    Foreground = isToday ? Ui.Brush("Ink") : weekend ? Ui.Brush("Muted") : Ui.Brush("Text"),
                    FontWeight = isToday ? FontWeights.Bold : FontWeights.Normal,
                },
            });
        }
    }
}
