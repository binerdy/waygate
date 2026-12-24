using System.IO.Compression;

namespace Waygate.Infrastructure.Storage;

// A campaign folder in one file, for backups and for passing it on.
internal static class CampaignArchive
{
    public static bool IsArchive(string path)
    {
        Span<byte> start = stackalloc byte[4];
        using var stream = File.OpenRead(path);
        return stream.ReadAtLeast(start, start.Length, false) == start.Length && start.SequenceEqual("PK\x3\x4"u8);
    }

    public static void Pack(string folder, string target, bool withPlaythroughs)
    {
        var temporary = target + ".new~";
        File.Delete(temporary);
        using (var archive = ZipFile.Open(temporary, ZipArchiveMode.Create))
        {
            foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
            {
                var name = Path.GetRelativePath(folder, file).Replace('\\', '/');
                if (name.EndsWith("open.lock", StringComparison.Ordinal) || (!withPlaythroughs && name.StartsWith(CampaignStore.PlaythroughFolder + "/", StringComparison.Ordinal)))
                {
                    continue;
                }

                // Pictures are compressed already.
                archive.CreateEntryFromFile(file, name, name.EndsWith(".yaml", StringComparison.Ordinal) || name.EndsWith(".jsonl", StringComparison.Ordinal) ? CompressionLevel.Fastest : CompressionLevel.NoCompression);
            }
        }

        File.Move(temporary, target, true);
    }

    public static void Unpack(string path, string folder) => ZipFile.ExtractToDirectory(path, folder);
}
