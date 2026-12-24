using Waygate.App.Controls;
using Waygate.App.Services;
using Waygate.App.Theming;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Core.Table;
using Waygate.Infrastructure.Sessions;

namespace Waygate.App.Views;

public sealed partial class ShellView : Grid, IAsyncDisposable
{
    private readonly AppServices services;
    private readonly DiceStage stage = new() { IsHitTestVisible = false };
    private readonly MomentStage moments = new() { IsHitTestVisible = false };
    private readonly ContentControl content = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch, IsTabStop = false };
    private readonly StackPanel toasts = new() { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 28), IsHitTestVisible = false };
    private readonly Backdrop backdrop;
    private readonly NoticeBar notices;
    private string font = ThemeService.Current.DisplayFont;
    private GameContext? game;
    private CampaignView? campaign;

    public ShellView(AppServices services)
    {
        this.services = services;
        this.RequestedTheme = ElementTheme.Dark;
        this.Background = Ui.Brush("StageBrush");
        this.backdrop = new Backdrop { PictureLoader = id => this.game?.PictureBytesAsync(id) ?? Task.FromResult<byte[]?>(null) };
        this.Children.Add(this.backdrop);
        this.notices = new NoticeBar(services.Updates, this.UpdateAsync);
        services.Updates.Changed += (_, _) => this.notices.Show(this.game?.Session);
        this.Children.Add(Ui.Rows("Auto,*", 0, this.notices, this.content));
        this.Children.Add(this.moments);
        this.Children.Add(this.stage);
        this.Children.Add(this.toasts);
        Ask.Host = this;
        Toaster.Shown = async (text, isError) => await this.ToastAsync(text, isError);

        // Fonts are not shared brushes, so a new theme needs new text blocks.
        ThemeService.Changed += (_, _) =>
        {
            if (this.font != ThemeService.Current.DisplayFont)
            {
                this.font = ThemeService.Current.DisplayFont;
                this.Render();
            }
        };
        Words.Changed += (_, _) => this.Render();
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
            if (this.services.Settings.Name.Length > 0 && this.game.State.Info.DungeonMaster != this.services.Settings.Name)
            {
                await this.game.SendAsync(new IntroduceDungeonMaster(this.services.Settings.Name));
            }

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
        ThemeService.Apply(ThemePalette.Find(this.services.Settings.ThemeId));
        this.Render();
    }

    private void OnGameChanged(object? sender, EventArgs e)
    {
        this.FollowTheme();
        this.notices.Show(this.game?.Session);
    }

    private async Task UpdateAsync(Action<int> progress)
    {
        if (this.game is { IsDungeonMaster: true, Session.OnlineMemberIds.Count: > 0 }
            && !await Ask.ConfirmAsync(Tr("Update now?"), Tr("Waygate restarts. Your players lose the connection until you open the campaign again."), Tr("Update and restart")))
        {
            return;
        }

        await this.services.Updates.DownloadAsync(progress);
        await this.LeaveAsync();
        this.services.Updates.Restart();
    }

    private void FollowTheme()
    {
        if (this.game?.State.Get<CampaignInfo>(CampaignInfo.FixedId) is { } info)
        {
            ThemeService.Apply(ThemePalette.Of(info));
            this.backdrop.Retry();
        }
    }

    private void Render()
    {
        this.notices.Show(this.game?.Session);
        if (this.game is null)
        {
            this.content.Content = new HomeView(this.services, this.OpenAsync);
            return;
        }

        var page = this.campaign?.PageId;
        this.campaign?.Stop();
        this.campaign = new CampaignView(this.game, this.stage, this.moments, page, this.LeaveAsync);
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
