using Uno.UI.Hosting;
using Velopack;

namespace Waygate.App;

public static class Program
{
    [STAThread]
    public static void Main()
    {
        // Velopack must run before any UI so install/update hooks can exit the process early.
        VelopackApp.Build().Run();
        UnoPlatformHostBuilder.Create()
            .App(() => new WaygateApplication())
            .UseX11()
            .UseMacOS()
            .UseWin32()
            .Build()
            .Run();
    }
}
