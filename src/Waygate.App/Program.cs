using Uno.UI.Hosting;
using Velopack;

namespace Waygate.App;

public static class Program
{
    [STAThread]
    public static void Main()
    {
        // Velopack must run before any UI so install/update hooks can exit the process early.
        // Applying is left to Updates, because it would also end a second Waygate that is hosting.
        VelopackApp.Build().SetAutoApplyOnStartup(false).Run();
        UnoPlatformHostBuilder.Create()
            .App(() => new WaygateApplication())
            .UseX11()
            .UseMacOS()
            .UseWin32()
            .Build()
            .Run();
    }
}
