using System.Windows;
using System.Windows.Controls;
using SmartSidebar.Core;

namespace SmartSidebar.Cards;

/// <summary>Il mese o la settimana in corso, con oggi evidenziato.</summary>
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
        var weekday = ((int)today.DayOfWeek + 6) % 7;
        var week = Config.Current.Calendar.WeekOnly;
        var first = week ? today.AddDays(-weekday) : new DateTime(today.Year, today.Month, 1);
        var last = week ? first.AddDays(6) : first.AddMonths(1).AddDays(-1);
        Month.Text = first.Month == last.Month ? $"{first:MMMM yyyy}"
                   : first.Year == last.Year ? $"{first:MMMM} - {last:MMMM yyyy}" : $"{first:MMMM yyyy} - {last:MMMM yyyy}";
        Extra = Todos.Giorni[weekday];
        Days.Children.Clear();
        foreach (var d in new[] { "L", "M", "M", "G", "V", "S", "D" })
            Days.Children.Add(new TextBlock { Text = d, Style = (Style)FindResource("Small"), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 4) });
        for (var i = 0; i < ((int)first.DayOfWeek + 6) % 7; i++) Days.Children.Add(new Border());
        for (var day = first; day <= last; day = day.AddDays(1))
        {
            var isToday = day == today;
            var weekend = day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            Days.Children.Add(new Border
            {
                Width = 26, Height = 26, CornerRadius = new CornerRadius(13),
                Background = isToday ? Accent : null,
                Child = new TextBlock
                {
                    Text = day.Day.ToString(), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                    Foreground = isToday ? Ui.Brush("Ink") : weekend ? Ui.Brush("Muted") : Ui.Brush("Text"),
                    FontWeight = isToday ? FontWeights.Bold : FontWeights.Normal,
                },
            });
        }
    }
}
