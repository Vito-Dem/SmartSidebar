using SmartSidebar.Core;

public class UpdaterTests
{
    const string Url = "https://github.com/Vito-Dem/SmartSidebar/releases/download/v0.4.0/SmartSidebar-win-x64.zip";

    static string Json(string tag = "v0.4.0", string name = Updater.Asset, string url = Url, string digest = "\"sha256:ABC123\"",
                       bool draft = false, bool pre = false) => $$"""
        {"tag_name": "{{tag}}", "draft": {{(draft ? "true" : "false")}}, "prerelease": {{(pre ? "true" : "false")}},
         "assets": [{"name": "altro.txt", "browser_download_url": "https://example.com/x"},
                    {"name": "{{name}}", "browser_download_url": "{{url}}", "digest": {{digest}}}]}
        """;

    [Fact]
    public void ReadsVersionZipAndFingerprint()
    {
        var r = Updater.Parse(Json())!;
        Assert.Equal(new Version(0, 4, 0), r.Version);
        Assert.Equal(Url, r.Url);
        Assert.Equal("abc123", r.Sha256);
    }

    [Fact]
    public void ShortTagIsTheSameVersion()
    {
        Assert.Equal(new Version(1, 2, 0), Updater.Parse(Json(tag: "1.2"))!.Version);
        Assert.Equal(new Version(1, 2, 0), Updater.Parse(Json(tag: "v1.2.0"))!.Version);
    }

    [Fact]
    public void OlderReleasesWithoutFingerprintStillWork() => Assert.Equal("", Updater.Parse(Json(digest: "null"))!.Sha256);

    [Theory]
    [InlineData("tag", "nuova-versione")]
    [InlineData("name", "SmartSidebar.zip")]
    [InlineData("url", "https://example.com/SmartSidebar-win-x64.zip")]
    [InlineData("url", "https://github.com/altro/SmartSidebar/releases/download/v0.4.0/SmartSidebar-win-x64.zip")]
    [InlineData("draft", "")]
    [InlineData("pre", "")]
    [InlineData("json", "")]
    public void IgnoresWhatIsNotAValidRelease(string what, string value) => Assert.Null(Updater.Parse(what switch
    {
        "tag" => Json(tag: value),
        "name" => Json(name: value),
        "url" => Json(url: value),
        "draft" => Json(draft: true),
        "pre" => Json(pre: true),
        _ => "{\"tag_name\": ",
    }));

    [Fact]
    public void KnowsItsOwnVersion() => Assert.True(Updater.Current >= new Version(0, 3, 0));
}
