using System.IO;
using System.Runtime.CompilerServices;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

static class Setup
{
    // i test non devono mai toccare i dati veri in %APPDATA%
    [ModuleInitializer]
    public static void UseTempData() =>
        Environment.SetEnvironmentVariable("SMARTSIDEBAR_DATA", Path.Combine(Path.GetTempPath(), "SmartSidebar.Tests", Guid.NewGuid().ToString("N")));
}
