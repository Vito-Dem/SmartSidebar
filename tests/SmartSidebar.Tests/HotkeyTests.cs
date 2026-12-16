using System.Windows.Input;
using SmartSidebar.Core;

public class HotkeyTests
{
    [Theory]
    [InlineData("Ctrl+Alt+S", ModifierKeys.Control | ModifierKeys.Alt, Key.S)]
    [InlineData("Ctrl+Maiusc+1", ModifierKeys.Control | ModifierKeys.Shift, Key.D1)]
    [InlineData("Win+F2", ModifierKeys.Windows, Key.F2)]
    [InlineData("F9", ModifierKeys.None, Key.F9)]
    [InlineData("Ctrl+OemPlus", ModifierKeys.Control, Key.OemPlus)]
    public void RoundTrips(string text, ModifierKeys mods, Key key)
    {
        Assert.Equal(new Hotkey(mods, key), Hotkey.Parse(text));
        Assert.Equal(text, new Hotkey(mods, key).ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("S")]           // da sola ruberebbe la lettera a tutti i programmi
    [InlineData("Maiusc+S")]
    [InlineData("Ctrl+Boh")]
    [InlineData("Pippo+S")]
    [InlineData("Ctrl+44")]
    public void Rejects(string text) => Assert.Null(Hotkey.Parse(text));

    [Fact]
    public void SeesWhenTaken()
    {
        var h = new Hotkey(ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift, Key.F23);
        Assert.True(h.IsFree());
        Assert.True(h.Register(IntPtr.Zero, 1));
        Assert.False(h.IsFree());
        Hotkey.Unregister(IntPtr.Zero, 1);
        Assert.True(h.IsFree());
    }
}
