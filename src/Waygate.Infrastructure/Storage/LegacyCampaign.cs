using System.Text.Json;
using Microsoft.Data.Sqlite;
using Waygate.Core;
using Waygate.Core.Campaigns;

namespace Waygate.Infrastructure.Storage;

// The first test versions kept a campaign in one database file.
internal static class LegacyCampaign
{
    public static bool IsLegacy(string path)
    {
        Span<byte> start = stackalloc byte[15];
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        return stream.ReadAtLeast(start, start.Length, false) == start.Length && start.SequenceEqual("SQLite format 3"u8);
    }

    public static void Convert(string file, string folder)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = file, Pooling = false }.ToString());
        connection.Open();
        using var store = CampaignStore.Open(folder);
        Read(connection, "SELECT hash, media_type, content FROM pictures", r => store.PutPicture(r.GetString(0), r.GetString(1), r.GetFieldValue<byte[]>(2)));
        var documents = new List<Document>();
        Read(connection, "SELECT json FROM documents", r => documents.Add(JsonSerializer.Deserialize<Document>(r.GetString(0), WaygateJson.Options) ?? throw new JsonException("An empty document.")));
        store.Replace(documents);
        if (!documents.OfType<Member>().Any())
        {
            store.KeepAsStart();
        }

        Read(connection, "SELECT name, value FROM settings", r => store.SetSetting(r.GetString(0), r.GetString(1)));
    }

    private static void Read(SqliteConnection connection, string sql, Action<SqliteDataReader> take)
    {
        using var command = connection.CreateCommand();
#pragma warning disable CA2100 // Every statement is a constant in this class.
        command.CommandText = sql;
#pragma warning restore CA2100
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            take(reader);
        }
    }
}
