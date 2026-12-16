using SmartSidebar.Core;

public class TodoParseTests
{
    static readonly DateOnly Monday = new(2026, 12, 7);

    [Theory]
    // giorno e ora
    [InlineData("domani 15:00 chiamare il Comune", "2026-12-08", "15:00", "chiamare il Comune")]
    [InlineData("riunione domani alle 15", "2026-12-08", "15:00", "riunione")]
    [InlineData("venerdì alle 15 riunione", "2026-12-11", "15:00", "riunione")]
    [InlineData("riunione venerdi alle 9:30", "2026-12-11", "09:30", "riunione")]
    [InlineData("riunione alle 15 venerdì prossimo", "2026-12-11", "15:00", "riunione")]
    [InlineData("lunedì palestra", "2026-12-14", null, "palestra")]
    [InlineData("venerdì 18 dentista", "2026-12-18", null, "dentista")]
    [InlineData("il 20 dicembre alle 10 dentista", "2026-12-20", "10:00", "dentista")]
    [InlineData("dentista domenica 20 dicembre alle 10", "2026-12-20", "10:00", "dentista")]
    [InlineData("rinnovare la tessera il 3 marzo", "2027-03-03", null, "rinnovare la tessera")]
    [InlineData("visita 15/1/2027 alle 8", "2027-01-15", "08:00", "visita")]
    [InlineData("consegna entro il 15/1", "2027-01-15", null, "consegna")]
    [InlineData("affitto il 5", "2027-01-05", null, "affitto")]
    [InlineData("relazione per domani", "2026-12-08", null, "relazione")]
    [InlineData("riunione 9.30", "2026-12-07", "09:30", "riunione")]
    // prezzi e giorni che fanno parte del testo
    [InlineData("pagare bolletta 12.50", "2026-12-07", null, "pagare bolletta 12.50")]
    [InlineData("domani pagare bolletta 12.50 alle 9", "2026-12-08", "09:00", "pagare bolletta 12.50")]
    [InlineData("12.50 euro a Mario", "2026-12-07", null, "12.50 euro a Mario")]
    [InlineData("prenotare la cena di venerdì", "2026-12-07", null, "prenotare la cena di venerdì")]
    [InlineData("festa il 31 febbraio", "2026-12-07", null, "festa il 31 febbraio")]
    public void Understands(string raw, string day, string? time, string text)
    {
        var p = Todos.Parse(raw, Monday);
        Assert.Equal((day, time, text), (p.Day.ToString("yyyy-MM-dd"), p.Time, p.Text));
    }

    [Fact]
    public void Repeats()
    {
        var p = Todos.Parse("palestra alle 18 ogni mercoledì", Monday);
        Assert.Equal(("palestra", "18:00", "weekly", 2, Monday.AddDays(2)), (p.Text, p.Time, p.Rep!.Kind, p.Rep.Wd, p.Day));
        p = Todos.Parse("bollette ogni mese il 31", new DateOnly(2027, 2, 1));
        Assert.Equal(("monthly", 31, new DateOnly(2027, 2, 28)), (p.Rep!.Kind, p.Rep.Md, p.Day));
        p = Todos.Parse("stand-up ogni giorno lavorativo 9.30", new DateOnly(2026, 12, 12));  // sabato
        Assert.Equal(("weekdays", "09:30", new DateOnly(2026, 12, 14)), (p.Rep!.Kind, p.Time, p.Day));
        p = Todos.Parse("! domani alle 15 chiamare Mario ogni lunedì", Monday);
        Assert.Equal((true, "chiamare Mario", Monday.AddDays(7)), (p.Star, p.Text, p.Day));
    }

    [Fact]
    public void Star()
    {
        Assert.True(Todos.Parse("comprare il pane !", Monday) is { Star: true, Text: "comprare il pane", Time: null, Rep: null });
        Assert.True(Todos.Parse("!comprare il pane", Monday) is { Star: true, Text: "comprare il pane" });
    }
}
