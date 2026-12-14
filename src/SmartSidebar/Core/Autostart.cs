using Microsoft.Win32;

namespace SmartSidebar.Core;

/// <summary>Avvio con Windows per questo utente (chiave Run): fa fede il registro, non config.json.</summary>
public static class Autostart
{
    const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run", Name = "SmartSidebar";

    public static bool Enabled
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(Key);
            return k?.GetValue(Name) != null;
        }
        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(Key);
            if (value) k.SetValue(Name, $"\"{Environment.ProcessPath}\"");
            else k.DeleteValue(Name, throwOnMissingValue: false);
        }
    }
}
