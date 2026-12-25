using System.Security.Cryptography;
using System.Text.Json;
using Waygate.Core;
using Waygate.Infrastructure.Hosting;
using Waygate.Infrastructure.Storage;

namespace Waygate.Infrastructure.Bundles;

// Knows the bundles that come with a release and keeps those that were fetched.
public sealed class BundleShelf(string folder, HttpClient http)
{
    private const string IndexFile = "bundles.json";
    private const string Broken = "This file does not contain a bundle.";

    private static readonly Uri Release = new("https://github.com/binerdy/waygate/releases/latest/download/", UriKind.Absolute);

    // Without a connection the last list is enough to use what is already here.
    public async Task<IReadOnlyList<BundleOffer>> OffersAsync(CancellationToken cancellationToken = default)
    {
        var kept = Path.Combine(folder, IndexFile);
        try
        {
            var bytes = await http.GetByteArrayAsync(new Uri(Release, IndexFile), cancellationToken);
            var offers = Read(bytes);
            Directory.CreateDirectory(folder);
            await File.WriteAllBytesAsync(kept, bytes, cancellationToken);
            return offers;
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or IOException or UnauthorizedAccessException || (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return File.Exists(kept) ? Read(await File.ReadAllBytesAsync(kept, cancellationToken)) : throw new RuleException("The list of bundles could not be loaded. Check the internet connection and try again.", exception);
        }
    }

    public bool IsHere(BundleOffer offer)
    {
        ArgumentNullException.ThrowIfNull(offer);
        return CampaignStore.IsCampaign(this.FolderOf(offer.Sha256));
    }

    public async Task<Bundle> OpenAsync(BundleOffer offer, Action<int> progress, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(offer);
        var target = this.FolderOf(offer.Sha256);
        if (!this.IsHere(offer))
        {
            Directory.CreateDirectory(folder);
            var loading = target + ".part";
            try
            {
                if (!await CheckedDownload.LoadAsync(http, new Uri(Release, offer.File), offer.Sha256, offer.Size, loading, progress, cancellationToken))
                {
                    throw new RuleException("The downloaded bundle is not the expected file, so it was thrown away.");
                }

                await Task.Run(() => Unfold(loading, target), cancellationToken);
            }
            catch (Exception exception) when (exception is HttpRequestException or IOException or UnauthorizedAccessException)
            {
                throw new RuleException("The bundle could not be downloaded. Check the internet connection and try again.", exception);
            }
            finally
            {
                File.Delete(loading);
            }
        }

        return await Task.Run(() => ReadBundle(target), cancellationToken);
    }

    // Every campaign file works, so a Dungeon Master can also take things over from an own campaign.
    public async Task<Bundle> OpenFileAsync(string path, CancellationToken cancellationToken = default)
    {
        await using var file = File.OpenRead(path);
        var target = this.FolderOf(Convert.ToHexStringLower(await SHA256.HashDataAsync(file, cancellationToken)));
        return await Task.Run(
            () =>
            {
                if (!CampaignStore.IsCampaign(target))
                {
                    Unfold(path, target);
                }

                return ReadBundle(target);
            },
            cancellationToken);
    }

    private static List<BundleOffer> Read(byte[] bytes) => JsonSerializer.Deserialize<List<BundleOffer>>(bytes, WaygateJson.Options) ?? [];

    private static void Unfold(string file, string target)
    {
        if (!CampaignLibrary.Unpack(file, target))
        {
            throw new RuleException(Broken);
        }
    }

    private static Bundle ReadBundle(string target)
    {
        try
        {
            return new Bundle(target);
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            throw new RuleException(Broken, exception);
        }
    }

    private string FolderOf(string sha256) => Path.Combine(folder, sha256[..16]);
}
