using System.IO;
using SmartSidebar.Core;

public class StoreTests
{
    public class Data { public int N { get; set; } }

    [Fact]
    public void BrokenFileFallsBackToPreviousCopyAndIsKept()
    {
        Store.Save("a.json", new Data { N = 1 });
        Store.Save("a.json", new Data { N = 2 });
        File.WriteAllText(Store.PathOf("a.json"), "{ rotto");
        Assert.Equal(1, Store.Load<Data>("a.json").N);

        Store.Save("a.json", new Data { N = 3 });
        Assert.Equal(3, Store.Load<Data>("a.json").N);
        Assert.Equal("{ rotto", File.ReadAllText(Directory.GetFiles(Store.Dir, "a.json.rovinato-*").Single()));
        Assert.Contains("1", File.ReadAllText(Store.PathOf("a.json.bak")));  // la copia buona non e' stata sovrascritta
    }

    [Fact]
    public void EmptyFileAfterPowerLoss()
    {
        Store.Save("b.json", new Data { N = 1 });
        Store.Save("b.json", new Data { N = 2 });
        File.WriteAllBytes(Store.PathOf("b.json"), new byte[64]);
        Assert.Equal(1, Store.Load<Data>("b.json").N);
    }

    [Fact]
    public void LogStaysSmall()
    {
        for (var i = 0; i < 200; i++) Store.Log(new string('x', 10_000));
        Assert.True(new FileInfo(Store.PathOf("smartsidebar.log")).Length < 600_000);
    }
}
