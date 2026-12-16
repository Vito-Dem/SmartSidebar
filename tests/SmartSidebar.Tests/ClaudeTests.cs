using System.IO;
using SmartSidebar.Core;

public class ClaudeTests
{
    static readonly DateTime T0 = new(2026, 12, 13, 10, 0, 0);
    static ClaudeSession S(ClaudeState state, string app = "local_1") => new("a", "Prova", "Progetto", state, T0, app);

    readonly ClaudeWatch _w = new();
    (int Alerts, int Clears) At(int sec, ClaudeSession? s, bool front = false)
    {
        var (a, c) = _w.Update(s == null ? [] : [s], front, T0.AddSeconds(sec));
        return (a.Count, c.Count);
    }

    [Fact]
    public void AlertsOncePerQuestionAndClearsWhenAnswered()
    {
        At(0, S(ClaudeState.Working));
        Assert.Equal(0, At(2, S(ClaudeState.Waiting)).Alerts);  // potrebbe risolversi da sola
        Assert.Equal(1, At(8, S(ClaudeState.Waiting)).Alerts);
        Assert.Equal(0, At(10, S(ClaudeState.Waiting)).Alerts);
        Assert.Equal(1, At(12, S(ClaudeState.Working)).Clears);
        At(14, S(ClaudeState.Waiting));
        Assert.Equal(1, At(20, S(ClaudeState.Waiting)).Alerts);
        Assert.Equal(1, At(22, null).Clears);  // sessione chiusa
    }

    [Fact]
    public void ShortPauseIsIgnored()
    {
        At(0, S(ClaudeState.Working));
        Assert.Equal(0, At(2, S(ClaudeState.Done)).Alerts);
        Assert.Equal(0, At(4, S(ClaudeState.Working)).Alerts);
        Assert.Equal(0, At(30, S(ClaudeState.Working)).Alerts);
    }

    [Fact]
    public void AtStartupOnlyQuestionsCount()
    {
        Assert.Equal(0, At(0, S(ClaudeState.Done)).Alerts);
        Assert.Equal(0, At(60, S(ClaudeState.Done)).Alerts);
        var w = new ClaudeWatch();
        Assert.Single(w.Update([S(ClaudeState.Waiting)], false, T0).Alert);
    }

    [Fact]
    public void WhileLookingAtClaude()
    {
        At(0, S(ClaudeState.Working));
        At(2, S(ClaudeState.Waiting), front: true);
        Assert.Equal(0, At(20, S(ClaudeState.Waiting), front: true).Alerts);
        Assert.Equal(1, At(22, S(ClaudeState.Waiting)).Alerts);      // se n'e' andato senza rispondere
        At(24, S(ClaudeState.Working));
        At(26, S(ClaudeState.Done), front: true);
        Assert.Equal(0, At(60, S(ClaudeState.Done)).Alerts);         // l'ha gia' visto finire
        At(62, S(ClaudeState.Working, app: ""));
        At(64, S(ClaudeState.Done, app: ""), front: true);
        Assert.Equal(1, At(70, S(ClaudeState.Done, app: ""), front: true).Alerts);  // in un terminale: l'app davanti non c'entra
    }

    [Fact]
    public void BarAnimatesOnlyWhileAnAnswerIsNeeded()
    {
        bool Needs(ClaudeState st, int sec, bool front = false, string app = "local_1") => ClaudeWatch.NeedsAnswer([S(st, app)], front, T0.AddSeconds(sec));
        Assert.False(Needs(ClaudeState.Waiting, 2));
        Assert.True(Needs(ClaudeState.Waiting, 6));
        Assert.False(Needs(ClaudeState.Waiting, 6, front: true));
        Assert.True(Needs(ClaudeState.Waiting, 6, front: true, app: ""));
        Assert.False(Needs(ClaudeState.Done, 60));
        Assert.False(Needs(ClaudeState.Working, 60));
    }

    [Fact]
    public void OldQuestionsStayInTheCardWithoutNoise()
    {
        var old = S(ClaudeState.Waiting) with { Since = T0.AddDays(-5) };
        Assert.Equal(0, At(0, old).Alerts);
        Assert.Equal(0, At(60, old).Alerts);
        Assert.False(ClaudeWatch.NeedsAnswer([old], false, T0));
        Assert.Single(Smart.Current([old], T0, TimeSpan.Zero));  // chi aspetta resta, qualunque durata si scelga
    }

    [Fact]
    public void OpenQuestionsFromTheApp()
    {
        ClaudeAsk Ask(string app, int days) => new(app, "cli-" + app, "Chat " + app, "P", T0.AddDays(-days), "confermi?");
        var running = new List<ClaudeSession> { S(ClaudeState.Done, "ferma") with { Id = "1" }, S(ClaudeState.Working, "lavora") with { Id = "2" } };
        var list = Claude.Merge(running, [Ask("ferma", 1), Ask("lavora", 1), Ask("chiusa", 2), Ask("scaduta", 8)], T0);
        Assert.Equal([("1", ClaudeState.Waiting, "confermi?"), ("cli-chiusa", ClaudeState.Waiting, "confermi?"), ("2", ClaudeState.Working, "")],
                     list.Select(s => (s.Id, s.State, s.Ask)));
    }

    [Fact]
    public void ReadsTheAppFiles()
    {
        var dir = Directory.CreateTempSubdirectory("claude-app").FullName;
        var sub = Directory.CreateDirectory(Path.Combine(dir, "a", "b")).FullName;
        void Write(string name, string json) => File.WriteAllText(Path.Combine(sub, name), json);
        Write("local_1.json", """{"sessionId":"local_1","cliSessionId":"x","title":"Pulizia","cwd":"C:\\Repo\\Uno","isArchived":false,"standingAsk":{"at":1796821984934},"postTurnSummary":{"needs_action":"conferma"}}""");
        Write("local_2.json", """{"sessionId":"local_2","title":"Archiviata","isArchived":true,"standingAsk":{"at":1796821984934}}""");
        Write("local_3.json", """{"sessionId":"local_3","title":"Senza domande","postTurnSummary":{"needs_action":"qualcosa"}}""");
        Write("local_4.json", """{"sessionId":"local_4","standingAsk":"altro formato"}""");
        Write("local_5.json", """{"sessi""");
        var a = Assert.Single(Claude.Asks([dir]));
        Assert.Equal(("local_1", "x", "Pulizia", "Uno", "conferma"), (a.AppId, a.Id, a.Title, a.Project, a.Text));
        // risposta data: l'app toglie la domanda dal file
        Write("local_1.json", """{"sessionId":"local_1","cliSessionId":"x","title":"Pulizia"}""");
        File.SetLastWriteTimeUtc(Path.Combine(sub, "local_1.json"), DateTime.UtcNow.AddSeconds(5));
        Assert.Empty(Claude.Asks([dir]));
    }

    [Fact]
    public void ReadsSessionFiles()
    {
        var dir = Directory.CreateTempSubdirectory("claude-test").FullName;
        File.WriteAllText(Path.Combine(dir, "1.json"), """{"pid":1,"sessionId":"a","cwd":"C:\\Repo\\Uno","procStart":"134416744316408597","entrypoint":"claude-desktop","hostSessionId":"local_1","name":"Primo","status":"busy","statusUpdatedAt":1797201233821}""");
        File.WriteAllText(Path.Combine(dir, "2.json"), """{"pid":2,"sessionId":"b","cwd":"C:\\Repo\\Due","entrypoint":"cli","status":"waiting","waitingFor":"input needed","statusUpdatedAt":1797201233821}""");
        File.WriteAllText(Path.Combine(dir, "3.json"), """{"pid":3,"sessionId":"c","cwd":"C:\\Repo\\Tre","status":"idle"}""");
        File.WriteAllText(Path.Combine(dir, "4.json"), """{"pid":4,"sessionId":"d","status":"stato nuovo"}""");
        File.WriteAllText(Path.Combine(dir, "5.json"), """{"pid":5,"sessi""");
        File.WriteAllText(Path.Combine(dir, "6.json"), """{"pid":6,"sessionId":"e","entrypoint":"claude-desktop","hostSessionId":"x&y=1","status":"idle"}""");
        var list = Claude.Read(dir, (pid, _) => pid != 3);
        Assert.Equal(["b", "e", "a"], list.Select(s => s.Id));
        Assert.Equal(("Due", ClaudeState.Waiting, ""), (list[0].Name, list[0].State, list[0].AppId));
        Assert.Equal("", list[1].AppId);
        Assert.Equal(("Primo", "Uno", "local_1"), (list[2].Name, list[2].Project, list[2].AppId));
        Assert.Empty(Claude.Read(Path.Combine(dir, "manca"), (_, _) => true));
    }
}
