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
