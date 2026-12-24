using Waygate.App.Controls;
using Waygate.App.Services;
using Waygate.App.Theming;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Infrastructure.Sessions;

namespace Waygate.App.Views;

public sealed partial class ShellView : Grid, IAsyncDisposable
{
    private readonly AppServices services;
    private readonly DiceStage stage = new() { IsHitTestVisible = false };
    private readonly ContentControl content = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch, IsTabStop = false };
    private readonly StackPanel toasts = new() { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 28), IsHitTestVisible = false };
    private GameContext? game;
    private CampaignView? campaign;

    public ShellView(AppServices services)
    {
        this.services = services;
        this.RequestedTheme = ElementTheme.Dark;
        this.Background = Ui.Brush("StageBrush");
        this.Children.Add(new Backdrop());
        this.Children.Add(this.content);
        this.Children.Add(this.stage);
        this.Children.Add(this.toasts);
        Ask.Host = this;
        Toaster.Shown = async (text, isError) => await this.ToastAsync(text, isError);

        // Fonts are not shared brushes, so a new theme needs new text blocks.
        ThemeService.Changed += (_, _) => this.Render();
        this.Render();
    }

    public async Task CloseAsync() => await this.LeaveAsync();

    public async ValueTask DisposeAsync()
    {
        await this.CloseAsync();
        if (this.game is not null)
        {
            await this.game.DisposeAsync();
        }
    }

    public async Task OpenAsync(IGameSession session)
    {
        await this.LeaveAsync();
        this.game = new GameContext(this.services, session);
        this.game.Changed += this.OnGameChanged;
        this.FollowTheme();
        this.Render();
        if (this.game.Hosting is { } hosting)
        {
            await hosting.StartAsync();
        }
        else if (session is RemoteSession remote)
        {
            await remote.ConnectAsync();
        }
    }

    public async Task LeaveAsync()
    {
        if (this.game is not { } open)
        {
            return;
        }

        this.campaign?.Stop();
        this.campaign = null;
        this.game = null;
        open.Changed -= this.OnGameChanged;
        await McpCard.StopAsync();
        await open.DisposeAsync();
        ThemeService.Apply(this.services.Settings.ThemeId);
    }

    private void OnGameChanged(object? sender, EventArgs e) => this.FollowTheme();

    private void FollowTheme()
    {
        if (this.game is null || !this.services.Settings.FollowsCampaignTheme || this.game.State.Get<CampaignInfo>(CampaignInfo.FixedId) is not { } info)
        {
            return;
        }

        if (ThemePalette.Find(info.Theme).Id != ThemeService.Current.Id)
        {
            ThemeService.Apply(info.Theme);
        }
    }

    private void Render()
    {
        if (this.game is null)
        {
            this.content.Content = new HomeView(this.services, this.OpenAsync);
            return;
        }

        var page = this.campaign?.PageId;
        this.campaign?.Stop();
        this.campaign = new CampaignView(this.game, this.stage, page, this.LeaveAsync);
        this.content.Content = this.campaign;
    }

    private async Task ToastAsync(string text, bool isError)
    {
        var card = Ui.Card(Ui.Row(10, Ui.Icon(isError ? Glyph.Clear : Glyph.Check, 14, isError ? "DangerBrush" : "SuccessBrush"), Ui.Text(text).At(maxWidth: 560)), 12, "PanelRaisedBrush");
        card.HorizontalAlignment = HorizontalAlignment.Center;
        this.toasts.Children.Add(card);
        await Task.Delay(isError ? 5000 : 2600);
        this.toasts.Children.Remove(card);
    }
}
