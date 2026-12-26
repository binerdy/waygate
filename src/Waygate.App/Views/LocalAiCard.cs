using System.Globalization;
using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Infrastructure.LocalAi;

namespace Waygate.App.Views;

// Sets up the AI that runs on this computer and shows what is there.
public sealed partial class LocalAiCard : UserControl
{
    private readonly AppServices services;
    private readonly LocalAiDesk desk;
    private readonly Action filled;
    private LocalModel texts;
    private bool wantsTexts = true;
    private bool wantsPictures;
    private bool isOpen;
    private bool wasLoading;

    public LocalAiCard(AppServices services, Action filled)
    {
        this.services = services;
        this.desk = services.LocalAi;
        this.filled = filled;
        this.texts = this.desk.Service.ModelFor(LocalUse.Texts) ?? LocalModel.Suggest(GC.GetGCMemoryInfo().TotalAvailableMemoryBytes);
        this.wantsPictures = LocalAiService.CanInstall(LocalUse.Pictures);
        this.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        this.Loaded += (_, _) => this.desk.Changed += this.OnChanged;
        this.Unloaded += (_, _) => this.desk.Changed -= this.OnChanged;
        this.Render();
    }

    private IReadOnlyList<LocalModel> Installed => [.. Enum.GetValues<LocalUse>().Select(this.desk.Service.ModelFor).OfType<LocalModel>()];

    private IReadOnlyList<LocalModel> Wanted => [.. new[] { this.wantsTexts ? this.texts : null, this.wantsPictures ? LocalModel.Pictures : null }.OfType<LocalModel>()];

    public void Refresh() => this.Render();

    private static string Gigabytes(long bytes) => (bytes / 1_000_000_000.0).ToString("0.0", Words.Culture);

    private static string Describe(LocalModel model)
    {
        var fit = Tr("for most computers");
        if (model == LocalModel.SmallTexts)
        {
            fit = Tr("for computers with little memory");
        }
        else if (model == LocalModel.LargeTexts)
        {
            fit = Tr("for a graphics card with 12 GB or more");
        }

        return $"{model.Name} · {Gigabytes(model.Size)} GB · {fit}";
    }

    private static string NameOf(LocalUse use) => use == LocalUse.Texts ? Tr("Texts") : Tr("Pictures");

    private void OnChanged(object? sender, EventArgs e)
    {
        var isDone = this.wasLoading && !this.desk.IsLoading;
        this.wasLoading = this.desk.IsLoading;
        if (isDone)
        {
            this.isOpen = this.desk.Problem.Length > 0;
            this.filled();
        }

        this.Render();
    }

    private void Render()
    {
        var installed = this.Installed;
        UIElement body;
        if (!LocalAiService.CanInstall(LocalUse.Texts))
        {
            body = Ui.Soft(Tr("There is no ready-made AI for this kind of computer yet."));
        }
        else if (this.desk.IsLoading)
        {
            body = this.Progress();
        }
        else if (this.isOpen || installed.Count == 0)
        {
            body = this.Form(installed.Count > 0);
        }
        else
        {
            body = this.Overview(installed);
        }

        this.Content = Ui.Card(Ui.Column(10,
            Ui.Text(Tr("AI on this computer"), 15, isBold: true),
            Ui.Soft(Tr("Free, without an account, and nothing you write leaves this computer. It needs a few gigabytes and is slower and less clever than a big service.")),
            this.desk.Problem.Length > 0 && !this.desk.IsLoading ? Ui.Text(Read(this.desk.Problem), brush: "DangerBrush") : null,
            body), 14, "PanelRaisedBrush");
    }

    private StackPanel Progress() => Ui.Column(8,
        Ui.Text(this.desk.Step.Length > 0 ? Tr($"Loading {this.desk.Step}: {this.desk.Percent} %") : Tr("Getting ready…")),
        Ui.Meter(this.desk.Percent / 100.0),
        Ui.Soft(Tr("You can close this window and go on playing meanwhile."), 12),
        Ui.Button(Tr("Cancel"), this.desk.Cancel).Align(HorizontalAlignment.Left));

    private StackPanel Form(bool canClose)
    {
        var missing = this.desk.Service.Missing(this.Wanted);
        var choice = Ui.Choice(LocalModel.ForTexts, this.texts, Describe, model =>
        {
            this.texts = model;
            this.Render();
        });
        return Ui.Column(10,
            Ui.Tick(Tr("Texts, ideas and answers"), this.wantsTexts, on => this.Choose(() => this.wantsTexts = on)),
            this.wantsTexts ? choice.Margin(28) : null,
            LocalAiService.CanInstall(LocalUse.Pictures) ? Ui.Tick(Tr("Pictures") + $" · {LocalModel.Pictures.Name} · {Gigabytes(LocalModel.Pictures.Size)} GB", this.wantsPictures, on => this.Choose(() => this.wantsPictures = on)) : null,
            Ui.Soft(Tr("Waygate loads llama.cpp and stable-diffusion.cpp from GitHub and the models from Hugging Face, all under free licences (MIT and Apache 2.0), and checks every file. New versions of the programs come by themselves."), 12),
            Ui.Flow(8,
                Ui.Primary(missing > 0 ? Tr($"Load {Gigabytes(missing)} GB and set up") : Tr("Set up"), this.SetUpAsync).Enabled(this.Wanted.Count > 0),
                canClose ? Ui.Button(Tr("Back"), () => this.Choose(() => this.isOpen = false)) : null));
    }

    private StackPanel Overview(IReadOnlyList<LocalModel> installed) => Ui.Column(8,
    [
        .. installed.Select(this.Line),
        Ui.Flow(8,
            Ui.Button(Tr("Change…"), () => this.Choose(this.Open)),
            Ui.Danger(Tr("Remove from this computer"), this.RemoveAsync)),
    ]);

    private Grid Line(LocalModel model)
    {
        var isUsed = this.services.Settings.Ai.IsLocal(model.Use);
        var version = this.desk.Service.VersionOf(model.Use) ?? string.Empty;
        return Ui.Columns("90,*,Auto", 10,
            Ui.Text(NameOf(model.Use)),
            Ui.Column(2, Ui.Text(model.Name, isBold: true), Ui.Soft(string.Create(CultureInfo.InvariantCulture, $"{(model.Use == LocalUse.Texts ? "llama.cpp" : "stable-diffusion.cpp")} {version}"), 12)),
            isUsed ? Ui.Chip(Tr("In use")) : Ui.Button(Tr("Use"), () => this.UseAsync(model)));
    }

    private void Open()
    {
        this.isOpen = true;
        this.wantsTexts = this.Installed.Any(m => m.Use == LocalUse.Texts);
        this.wantsPictures = this.Installed.Any(m => m.Use == LocalUse.Pictures);
    }

    private void Choose(Action change)
    {
        change();
        this.Render();
    }

    private Task SetUpAsync()
    {
        this.wasLoading = true;
        _ = Ui.RunAsync(null, () => this.desk.SetUpAsync(this.Wanted));
        return Task.CompletedTask;
    }

    private async Task UseAsync(LocalModel model)
    {
        await this.desk.UseAsync(model);
        this.filled();
    }

    private async Task RemoveAsync()
    {
        if (await Ask.ConfirmAsync(Tr("Remove the AI from this computer?"), Tr("The programs and models are deleted. You can load them again at any time."), Tr("Remove from this computer")))
        {
            await this.desk.RemoveAsync();
            this.filled();
        }
    }
}
