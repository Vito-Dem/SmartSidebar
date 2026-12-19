using SmartSidebar.Core;

public class ScreensTests
{
    static Screen Make(int n, int left, int top, int w, int h, bool primary = false) =>
        new($@"\\.\DISPLAY{n}", new Native.RECT { Left = left, Top = top, Right = left + w, Bottom = top + h },
            new Native.RECT { Left = left, Top = top, Right = left + w, Bottom = top + h - 48 }, primary, 1);

    static readonly Screen Main = Make(1, 0, 0, 1920, 1080, true);
    static readonly List<Screen> All =
    [
        Main,
        Make(2, 1920, 0, 2560, 1440),
        Make(3, -1280, 0, 1280, 1024),
        Make(4, 0, -1080, 1920, 1080),
    ];

    [Theory]
    [InlineData(@"\\.\DISPLAY2", 2)]
    [InlineData("", 1)]                 // mai scelto: il principale
    [InlineData(@"\\.\DISPLAY9", 1)]    // scollegato: il principale
    public void PicksTheChosenScreen(string device, int number) => Assert.Equal(number, Screens.Pick(All, device).Number);

    [Theory]
    [InlineData(0, "Schermo 1 · principale · 1920×1080")]
    [InlineData(1, "Schermo 2 · a destra · 2560×1440")]
    [InlineData(2, "Schermo 3 · a sinistra · 1280×1024")]
    [InlineData(3, "Schermo 4 · sopra · 1920×1080")]
    public void SaysWhereTheScreenIs(int index, string label) => Assert.Equal(label, Screens.Label(All[index], Main));

    [Fact]
    public void ListsTheScreensOfThisPc() => Assert.Single(Screens.All(), s => s.Primary);
}
