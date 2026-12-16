using System.Text.Json;
using SmartSidebar.Core;

public class SmartTests
{
    static readonly DateTime Now = new(2026, 12, 14, 10, 0, 0);

    [Fact]
    public void ClaudeForgetsSessionsDoneLongAgo()
    {
        static ClaudeSession S(string id, ClaudeState st, int minAgo) => new(id, id, "", st, Now.AddMinutes(-minAgo), "");
        var list = new[] { S("aspetta", ClaudeState.Waiting, 500), S("lavora", ClaudeState.Working, 500), S("appena", ClaudeState.Done, 20), S("vecchia", ClaudeState.Done, 61) };
        Assert.Equal(["aspetta", "lavora", "appena"], Smart.Current(list, Now, TimeSpan.FromHours(1)).Select(s => s.Id));
        // durata scelta nelle impostazioni: 15 minuti tolgono anche quella di 20 minuti fa, un giorno le tiene tutte
        Assert.Equal(["aspetta", "lavora"], Smart.Current(list, Now, TimeSpan.FromMinutes(15)).Select(s => s.Id));
        Assert.Equal(["aspetta", "lavora", "appena", "vecchia"], Smart.Current(list, Now, TimeSpan.FromDays(1)).Select(s => s.Id));
        // 0: le finite spariscono subito, chi lavora o aspetta resta
        Assert.Equal(["aspetta", "lavora"], Smart.Current(list, Now, TimeSpan.Zero).Select(s => s.Id));
    }

    [Fact]
    public void MailOnlyIfUnreadOrBroken()
    {
        static MailItem M(bool unread) => new("a", "A", "Mario", "Ciao", Now, unread, "");
        Assert.False(Smart.HasNews(new([], 0, [])));
        Assert.False(Smart.HasNews(new([M(false)], 0, [])));
        Assert.True(Smart.HasNews(new([M(true)], 1, [])));
        Assert.True(Smart.HasNews(new([], 0, [("A", "accesso rifiutato")])));
    }

    [Theory]
    [InlineData("playing", null, true)]
    [InlineData("paused", 5, true)]
    [InlineData("paused", 11, false)]
    [InlineData("paused", null, false)]  // gia' in pausa quando e' partita la barra
    [InlineData("closed", 1, false)]
    public void Music(string state, int? minAgo, bool on) =>
        Assert.Equal(on, Smart.IsMusicOn(state, minAgo is int m ? Now.AddMinutes(-m) : null, Now));

    [Theory]
    [InlineData(40, 50, 60, 200, "")]
    [InlineData(95, 50, 60, 200, "sotto sforzo")]
    [InlineData(40, 93, 60, 200, "memoria quasi piena")]
    [InlineData(40, 50, 97, 12, "disco quasi pieno")]
    [InlineData(40, 50, 92, 160, "")]  // disco grande: in percentuale e' pieno, ma c'e' ancora posto
    public void Pc(double cpu, double mem, double disk, double free, string expected) =>
        Assert.Equal(expected, Smart.PcTrouble(cpu, new SystemStats(0, mem, 0, 16, disk, free)));

    [Fact]
    public void ChoicePerCard()
    {
        // configurazione salvata da una versione che non aveva questa scelta
        var cfg = JsonSerializer.Deserialize<Config>("""{"Cards":[{"Id":"posta","Show":true},{"Id":"musica","Show":true,"Always":true}]}""")!;
        var cards = cfg.CardLayout().ToDictionary(c => c.Id);
        Assert.True(cards["posta"].OnlyWhenUseful);
        Assert.False(cards["musica"].OnlyWhenUseful);
        Assert.False(cards["focus"].OnlyWhenUseful);
        Assert.False(cards["dafare"].OnlyWhenUseful);
        Assert.All(Smart.Cards.Keys, id => Assert.Contains(Config.AllCards, c => c.Id == id));
    }
}
