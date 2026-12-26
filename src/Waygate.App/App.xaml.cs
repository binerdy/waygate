using Waygate.App.Services;
using Waygate.App.Theming;
using Waygate.App.Views;

namespace Waygate.App;

public sealed partial class WaygateApplication : Application
{
    private Window? window;

    public WaygateApplication()
    {
        this.InitializeComponent();
        this.UnhandledException += (_, e) =>
        {
            CrashLog.Write(e.Exception);
            Toaster.Fail(Tr("Something went wrong. The details are in crash.log."));
            e.Handled = true;
        };
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        ThemeService.Prepare(this.Resources);
        this.window = new Window { Title = "Waygate" };
        if (OperatingSystem.IsWindows())
        {
            this.window.AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "Icons", "waygate.ico"));
        }

        this.window.AppWindow.Resize(new Windows.Graphics.SizeInt32(1440, 900));
        var services = await AppServices.CreateAsync();
        Words.Use(services.Settings.Language);
        ThemeService.Apply(ThemePalette.Find(services.Settings.ThemeId));
        if (services.Updates.IsInstalled && !Updates.IsRunningTwice())
        {
            var start = new StartView(services);
            this.window.Content = start;
            this.window.Activate();
            await start.UpdateAsync();
        }

        var shell = new ShellView(services);
        this.window.Content = shell;
        this.window.Closed += async (_, _) => await shell.CloseAsync();
        this.window.Closed += (_, _) => services.LocalAi.Dispose();
        this.window.Activate();
        _ = services.LocalAi.WatchAsync();
        await services.Updates.WatchAsync();
    }
}
