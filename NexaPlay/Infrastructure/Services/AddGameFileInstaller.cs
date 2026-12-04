using System.IO.Compression;

namespace NexaPlay.Infrastructure.Services;

internal static class AddGameFileInstaller
{
    internal static readonly string[] LuaFolders = ["stplug-in", "lua"];

    internal static string Install(string appId, string zipPath, string steamPath, CancellationToken ct, string? luaRoot = null)
    {
        AddGamePayloadBuilder.ValidateInstallable(zipPath, appId, ct);
        using var archive = ZipFile.OpenRead(zipPath);
        var lua = AddGamePayloadBuilder.SelectLua(archive, appId);
        var destinations = LuaFolders.Select(folder =>
            (Entry: lua, Path: Path.Combine(luaRoot ?? steamPath, "config", folder, appId + ".lua"))).ToList();
        destinations.AddRange(archive.Entries.Where(e => e.FullName.EndsWith(".manifest", StringComparison.OrdinalIgnoreCase))
            .GroupBy(e => Path.GetFileName(e.FullName.Replace('\\', '/')), StringComparer.OrdinalIgnoreCase)
            .Select(group => (group.Last(), Path.Combine(steamPath, "config", "depotcache", group.Key))));

        var staged = new List<(string Target, string Temp, string Backup, bool Existed)>();
        var committed = new List<(string Target, string Backup, bool Existed)>();
        var preserveBackups = false;
        try
        {
            // Stage every byte before changing existing files. Large members are streamed, never loaded into RAM.
            foreach (var (entry, destination) in destinations)
            {
                ct.ThrowIfCancellationRequested();
                EnsureSafePath(destination);
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                var suffix = "." + Guid.NewGuid().ToString("N");
                var item = (destination, destination + suffix + ".tmp", destination + suffix + ".backup", File.Exists(destination));
                staged.Add(item);
                using var input = entry.Open();
                using var output = new FileStream(item.Item2, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                AddGamePayloadBuilder.CopyBounded(input, output, entry.Length, ct);
                output.Flush(flushToDisk: true);
            }
            foreach (var item in staged)
            {
                ct.ThrowIfCancellationRequested();
                EnsureSafePath(item.Target);
                if (item.Existed) File.Replace(item.Temp, item.Target, item.Backup);
                else File.Move(item.Temp, item.Target);
                committed.Add((item.Target, item.Backup, item.Existed));
            }
        }
        catch (Exception error)
        {
            foreach (var item in committed.AsEnumerable().Reverse())
            {
                try
                {
                    if (item.Existed) File.Move(item.Backup, item.Target, overwrite: true);
                    else File.Delete(item.Target);
                }
                catch { preserveBackups = true; }
            }
            if (preserveBackups)
                throw new IOException("Pemasangan gagal dan sebagian file belum dapat dipulihkan. Backup dipertahankan di folder tujuan; tutup Steam lalu coba lagi.", error);
            throw;
        }
        finally
        {
            foreach (var item in staged)
            {
                TryDelete(item.Temp);
                if (!preserveBackups) TryDelete(item.Backup);
            }
        }
        return destinations[0].Path;
    }

    internal static void EnsureSafePath(string path)
    {
        for (string? current = Path.GetFullPath(path); current is not null; current = Path.GetDirectoryName(current))
        {
            if ((File.Exists(current) || Directory.Exists(current)) &&
                (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Folder atau file Steam tujuan tidak boleh berupa symbolic link.");
        }
    }

    private static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
