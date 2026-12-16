using SmartSidebar.Core;

public class TodosTests
{
    static readonly Todos T = Todos.Instance;
    static string In(int days) => DateTime.Today.AddDays(days).ToString("dd/MM/yyyy");

    public TodosTests() { foreach (var t in T.Items.ToList()) T.Remove(t.Id); }

    [Fact]
    public void DoneButtonNeverUndoes()
    {
        var t = T.Add("prova")!;
        T.SetDone(t.Id, true);
        T.SetDone(t.Id, true);
        Assert.True(T.Get(t.Id)!.Done);
    }

    [Fact]
    public void RemindsWhatWasMissedWhileThePcWasOff()
    {
        var t = T.Add($"{In(1)} alle 10 dentista")!;
        Assert.Null(T.Due(DateTime.Now));
        Assert.Same(t, T.Due(DateTime.Today.AddDays(3)));
        T.Reminded(t.Id);
        Assert.Null(T.Due(DateTime.Today.AddDays(3)));
    }

    [Fact]
    public void SnoozeSurvivesMidnight()
    {
        var t = T.Add($"{In(1)} alle 10 dentista")!;
        T.Reminded(t.Id);
        T.SnoozeMinutes(t.Id, 60 * 48);  // oltre il giorno della cosa
        Assert.Null(T.Due(DateTime.Today.AddDays(1).AddHours(11)));
        Assert.Same(t, T.Due(DateTime.Now.AddHours(49)));
    }

    [Fact]
    public void TimeAlreadyPastDoesNotRemindAtOnce()
    {
        T.Add("alle 0 prova");
        Assert.Null(T.Due(DateTime.Now));
    }

    [Fact]
    public void FutureItemKeepsItsDayWhenEdited()
    {
        var t = T.Add($"{In(5)} alle 10 dentista")!;
        Assert.Equal($"{In(5)} 10:00 dentista", Todos.AsText(t));
        T.Edit(t.Id, Todos.AsText(t) + " Rossi");
        Assert.Equal((DateTime.Today.AddDays(5), "10:00", "dentista Rossi"), (Todos.DayOf(t).ToDateTime(default), t.Time, t.Text));
        Assert.Single(T.Later());
        T.Edit(t.Id, "dentista");  // tolta la data: torna a oggi
        Assert.Empty(T.Later());
    }

    [Fact]
    public void MailSubjectIsNotInterpreted()
    {
        var t = T.AddPlain("Rispondere a Anna: venerdì alle 15?");
        Assert.Equal(("Rispondere a Anna: venerdì alle 15?", null), (t.Text, t.Time));
    }
}
