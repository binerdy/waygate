using System.Text.Json;
using Waygate.Core;
using Waygate.Core.Catalog;
using Waygate.Infrastructure.Storage;

namespace Waygate.Infrastructure.Sessions;

// Pictures added without the hub; they have to arrive before the edits that use them.
internal sealed class PictureOutbox(CampaignStore cache)
{
    private const string Setting = "picture-outbox";

    private readonly Lock gate = new();

    public string? Next
    {
        get
        {
            lock (this.gate)
            {
                return this.Read().FirstOrDefault();
            }
        }
    }

    public void Add(Picture picture, byte[] content)
    {
        lock (this.gate)
        {
            cache.PutPicture(picture.Id, picture.MediaType, content);
            this.Write([.. this.Read().Where(id => id != picture.Id), picture.Id]);
        }
    }

    public void Remove(string pictureId)
    {
        lock (this.gate)
        {
            this.Write([.. this.Read().Where(id => id != pictureId)]);
        }
    }

    private List<string> Read() => cache.GetSetting(Setting) is { Length: > 0 } json ? JsonSerializer.Deserialize<List<string>>(json, WaygateJson.Options)! : [];

    private void Write(List<string> ids) => cache.SetSetting(Setting, JsonSerializer.Serialize(ids, WaygateJson.Options));
}
