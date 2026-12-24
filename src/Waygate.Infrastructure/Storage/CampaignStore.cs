using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Waygate.Core;
using Waygate.Core.Campaigns;
using Waygate.Core.Table;

namespace Waygate.Infrastructure.Storage;

public sealed class CampaignStore : IDisposable
{
    public const string Extension = ".waygate";
    private const int KeptBackups = 10;

    private readonly SqliteConnection connection;
    private readonly Lock gate = new();

    private CampaignStore(string path, SqliteConnection connection)
    {
        this.Path = path;
        this.connection = connection;
    }

    public string Path { get; }

    public static CampaignStore Open(string path)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path))!);
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        try
        {
            connection.Open();
            using var setup = connection.CreateCommand();
            setup.CommandText = """
                PRAGMA journal_mode = WAL;
                PRAGMA synchronous = NORMAL;
                CREATE TABLE IF NOT EXISTS documents (id TEXT PRIMARY KEY, json TEXT NOT NULL);
                CREATE TABLE IF NOT EXISTS revisions (number INTEGER PRIMARY KEY, json TEXT NOT NULL, undoes INTEGER NULL, undone INTEGER NOT NULL DEFAULT 0);
                CREATE TABLE IF NOT EXISTS pictures (hash TEXT PRIMARY KEY, media_type TEXT NOT NULL, content BLOB NOT NULL);
                CREATE TABLE IF NOT EXISTS settings (name TEXT PRIMARY KEY, value TEXT NOT NULL);
                """;
            setup.ExecuteNonQuery();
            return new CampaignStore(path, connection);
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    public CampaignState Load()
    {
        lock (this.gate)
        {
            var documents = this.Query("SELECT json FROM documents", r => JsonSerializer.Deserialize<Document>(r.GetString(0), WaygateJson.Options) ?? throw new JsonException("An empty document."));
            var revision = this.Query("SELECT COALESCE(MAX(number), 0) FROM revisions", r => r.GetInt64(0))[0];
            return CampaignState.From(documents, revision);
        }
    }

    public void Append(Revision revision)
    {
        ArgumentNullException.ThrowIfNull(revision);
        lock (this.gate)
        {
            using var transaction = this.connection.BeginTransaction();
            foreach (var change in revision.Changes)
            {
                if (change.After is null)
                {
                    this.Execute("DELETE FROM documents WHERE id = $id", ("$id", change.DocumentId));
                }
                else
                {
                    this.Execute("INSERT OR REPLACE INTO documents (id, json) VALUES ($id, $json)", ("$id", change.DocumentId), ("$json", JsonSerializer.Serialize(change.After, WaygateJson.Options)));
                }
            }

            this.Execute(
                "INSERT INTO revisions (number, json, undoes, undone) VALUES ($number, $json, $undoes, $undone)",
                ("$number", revision.Number),
                ("$json", JsonSerializer.Serialize(revision, WaygateJson.Options)),
                ("$undoes", revision.Undoes is { } target ? target : DBNull.Value),
                ("$undone", revision.IsUndoable ? 0 : 1));
            if (revision.Undoes is { } undone)
            {
                this.Execute("UPDATE revisions SET undone = 1 WHERE number = $number", ("$number", undone));
            }

            transaction.Commit();
        }
    }

    public Revision? LastUndoable()
    {
        lock (this.gate)
        {
            return this.Query("SELECT json FROM revisions WHERE undone = 0 AND undoes IS NULL ORDER BY number DESC LIMIT 1", r => JsonSerializer.Deserialize<Revision>(r.GetString(0), WaygateJson.Options)).FirstOrDefault();
        }
    }

    // Used by players' copies, where the hub's documents simply replace the cached ones.
    public void Replace(IEnumerable<Document> documents)
    {
        ArgumentNullException.ThrowIfNull(documents);
        lock (this.gate)
        {
            using var transaction = this.connection.BeginTransaction();
            this.Execute("DELETE FROM documents");
            foreach (var document in documents)
            {
                this.Execute("INSERT INTO documents (id, json) VALUES ($id, $json)", ("$id", document.Id), ("$json", JsonSerializer.Serialize(document, WaygateJson.Options)));
            }

            transaction.Commit();
        }
    }

    public void Merge(IEnumerable<Document> changed, IEnumerable<string> removed)
    {
        ArgumentNullException.ThrowIfNull(changed);
        ArgumentNullException.ThrowIfNull(removed);
        lock (this.gate)
        {
            using var transaction = this.connection.BeginTransaction();
            foreach (var document in changed)
            {
                this.Execute("INSERT OR REPLACE INTO documents (id, json) VALUES ($id, $json)", ("$id", document.Id), ("$json", JsonSerializer.Serialize(document, WaygateJson.Options)));
            }

            foreach (var id in removed)
            {
                this.Execute("DELETE FROM documents WHERE id = $id", ("$id", id));
            }

            transaction.Commit();
        }
    }

    public void PutPicture(string hash, string mediaType, byte[] content)
    {
        lock (this.gate)
        {
            this.Execute("INSERT OR IGNORE INTO pictures (hash, media_type, content) VALUES ($hash, $type, $content)", ("$hash", hash), ("$type", mediaType), ("$content", content));
        }
    }

    public PictureContent? GetPicture(string hash)
    {
        lock (this.gate)
        {
            return this.Query("SELECT media_type, content FROM pictures WHERE hash = $hash", r => new PictureContent(r.GetString(0), r.GetFieldValue<byte[]>(1)), ("$hash", hash)).FirstOrDefault();
        }
    }

    public string? GetSetting(string name)
    {
        lock (this.gate)
        {
            return this.Query("SELECT value FROM settings WHERE name = $name", r => r.GetString(0), ("$name", name)).FirstOrDefault();
        }
    }

    public void SetSetting(string name, string value)
    {
        lock (this.gate)
        {
            this.Execute("INSERT OR REPLACE INTO settings (name, value) VALUES ($name, $value)", ("$name", name), ("$value", value));
        }
    }

    public string BackUp(string folder, DateTimeOffset now)
    {
        Directory.CreateDirectory(folder);
        var name = System.IO.Path.GetFileNameWithoutExtension(this.Path);
        var target = System.IO.Path.Combine(folder, string.Create(CultureInfo.InvariantCulture, $"{name}-{now:yyyyMMdd-HHmmss}{Extension}"));
        this.CopyTo(target);
        foreach (var old in Directory.EnumerateFiles(folder, $"{name}-*{Extension}").OrderDescending(StringComparer.Ordinal).Skip(KeptBackups))
        {
            File.Delete(old);
        }

        return target;
    }

    public void CopyTo(string path)
    {
        lock (this.gate)
        {
            File.Delete(path);
            this.Execute("VACUUM INTO $path", ("$path", path));
        }
    }

    public void Dispose() => this.connection.Dispose();

    private void Execute(string sql, params (string Name, object Value)[] parameters)
    {
        using var command = this.Prepare(sql, parameters);
        command.ExecuteNonQuery();
    }

    private List<T> Query<T>(string sql, Func<SqliteDataReader, T> read, params (string Name, object Value)[] parameters)
    {
        using var command = this.Prepare(sql, parameters);
        using var reader = command.ExecuteReader();
        var rows = new List<T>();
        while (reader.Read())
        {
            rows.Add(read(reader));
        }

        return rows;
    }

    private SqliteCommand Prepare(string sql, (string Name, object Value)[] parameters)
    {
        var command = this.connection.CreateCommand();
#pragma warning disable CA2100 // Every statement is a constant in this class; values are always parameters.
        command.CommandText = sql;
#pragma warning restore CA2100
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        return command;
    }
}
