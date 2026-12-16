using System.IO;
using SmartSidebar.Core;

public class GitClientsTests
{
    [Theory]
    [InlineData(GitClients.Repo, @"C:\Progetti\App", "\"C:\\Progetti\\App\"")]
    [InlineData(GitClients.Repo, @"C:\Progetti\App\", "\"C:\\Progetti\\App\"")]  // il \ finale chiuderebbe male le virgolette
    [InlineData("/command:log /path:\"{repo}\"", @"D:\x", "/command:log /path:\"D:\\x\"")]
    public void PutsTheRepositoryInTheArguments(string template, string repo, string expected) =>
        Assert.Equal(expected, GitClients.Arguments(template, repo));

    [Fact]
    public void PicksTheNewestVersionFolder()
    {
        var root = Path.Combine(Path.GetTempPath(), "SmartSidebar.Tests", Guid.NewGuid().ToString("N"), "gitkraken");
        foreach (var v in new[] { "app-9.2.1", "app-10.0.0", "app-10.0.0-beta" })
        {
            Directory.CreateDirectory(Path.Combine(root, v));
            if (!v.EndsWith("beta")) File.WriteAllText(Path.Combine(root, v, "gitkraken.exe"), "");
        }
        Directory.CreateDirectory(Path.Combine(root, "app-11.0.0"));  // aggiornamento a meta': niente programma dentro
        var found = GitClients.Find(new GitClient("GitKraken", "", Path.Combine(root, "app-*", "gitkraken.exe")));
        Assert.Equal(Path.Combine(root, "app-10.0.0", "gitkraken.exe"), found);
    }

    [Fact]
    public void FirstPlaceThatExistsWins()
    {
        var dir = Path.Combine(Path.GetTempPath(), "SmartSidebar.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var exe = Path.Combine(dir, "Fork.exe");
        File.WriteAllText(exe, "");
        Assert.Equal(exe, GitClients.Find(new GitClient("Fork", "", Path.Combine(dir, "manca", "Fork.exe"), exe)));
        Assert.Equal("", GitClients.Find(new GitClient("Fork", "", Path.Combine(dir, "manca", "Fork.exe"))));
    }

    [Fact]
    public void DoesNotOpenWhatIsNotThere()
    {
        Assert.False(GitClients.Open(new GitClientSettings(), Path.GetTempPath()));
        Assert.False(GitClients.Open(new GitClientSettings { Name = "Altro programma", Path = @"C:\non\esiste.exe" }, Path.GetTempPath()));
    }
}
