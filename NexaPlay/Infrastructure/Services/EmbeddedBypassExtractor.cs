using SharpCompress.Archives;
using SharpCompress.Readers;
using System.Diagnostics;
using System.Security.Cryptography;

namespace NexaPlay.Infrastructure.Services;

internal sealed class EmbeddedBypassExtractor
{
    private const string ResourceName = "NexaPlay.Bypass.UnRAR.exe";
    internal const string ToolSha256 = "0d6b63ab2cf10c9b55eabc046580fcbf36c85f9459d3c2316493315674aadc72";
    private static readonly uint[] CrcTable = BuildCrcTable();

    internal static string PrepareTool(string directory)
    {
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "UnRAR.exe");
        AddGameFileInstaller.EnsureSafePath(path);
        if (File.Exists(path))
        {
            using var existing = File.OpenRead(path);
            if (Convert.ToHexString(SHA256.HashData(existing)).Equals(ToolSha256, StringComparison.OrdinalIgnoreCase)) return path;
        }
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using var source = typeof(EmbeddedBypassExtractor).Assembly.GetManifestResourceStream(ResourceName)
                ?? throw new IOException("UnRAR bawaan tidak tersedia. Unduh ulang NexaPlay.");
            using (var output = File.Create(temporary)) source.CopyTo(output, 81920);
            using (var check = File.OpenRead(temporary))
                if (!Convert.ToHexString(SHA256.HashData(check)).Equals(ToolSha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Komponen UnRAR gagal diverifikasi.");
            File.Move(temporary, path, overwrite: true);
            return path;
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    internal static void Validate(IReadOnlyList<string> volumes, string destination, string? password, CancellationToken ct)
    {
        using var archive = ArchiveFactory.OpenArchive(volumes.Select(p => new FileInfo(p)).ToArray(),
            new ReaderOptions { Password = password, LeaveStreamOpen = false });
        var count = 0;
        long expanded = 0;
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in archive.Entries)
        {
            ct.ThrowIfCancellationRequested();
            if (++count > 20000) throw new InvalidDataException("Arsip bypass memiliki terlalu banyak file.");
            if (!string.IsNullOrEmpty(entry.LinkTarget) || (entry.Attrib.GetValueOrDefault() & (int)FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Arsip bypass tidak boleh berisi symbolic link.");
            var name = (entry.Key ?? "").Replace('\\', '/').TrimEnd('/');
            if (name.Length == 0) continue;
            SafePath(destination, name);
            if (entry.IsDirectory) continue;
            if (!names.Add(name)) throw new InvalidDataException("Path file arsip bypass duplikat.");
            if (entry.Size < 0 || entry.Size > 16L * 1024 * 1024 * 1024 - expanded)
                throw new InvalidDataException("Hasil ekstraksi bypass melebihi batas 16 GiB.");
            expanded += entry.Size;
        }
        if (names.Count == 0) throw new InvalidDataException("Arsip bypass tidak berisi file.");
    }

    internal static string SafePath(string root, string relative)
    {
        if (string.IsNullOrWhiteSpace(relative) || Path.IsPathRooted(relative)) throw new InvalidDataException("Path arsip bypass tidak valid.");
        var parts = relative.Replace('\\', '/').Split('/');
        if (parts.Any(p => p.Length == 0 || p is "." or ".." || p.Contains(':') || p.EndsWith('.') || p.EndsWith(' ')))
            throw new InvalidDataException("Path arsip bypass keluar dari folder tujuan.");
        var fullRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        var path = Path.GetFullPath(Path.Combine(fullRoot, Path.Combine(parts)));
        if (!path.StartsWith(fullRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Path arsip bypass keluar dari folder tujuan.");
        AddGameFileInstaller.EnsureSafePath(path);
        return path;
    }

    internal static async Task ExtractAsync(string tool, string firstVolume, string destination, string? password, CancellationToken ct)
    {
        var start = new ProcessStartInfo(tool)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true,
            RedirectStandardError = true, RedirectStandardInput = true,
            WorkingDirectory = Path.GetDirectoryName(firstVolume)!
        };
        foreach (var argument in new[] { "x", "-idq", "-y", "-o+", "-p" + (string.IsNullOrEmpty(password) ? "-" : password), "--", firstVolume, destination + Path.DirectorySeparatorChar })
            start.ArgumentList.Add(argument);
        await RunProcessAsync(start, TimeSpan.FromMinutes(20), ct).ConfigureAwait(false);
    }

    internal static void ExtractZip(string path, string destination, string? password, CancellationToken ct)
    {
        using var archive = ArchiveFactory.OpenArchive(path, new ReaderOptions { Password = password, LeaveStreamOpen = false });
        long total = 0;
        foreach (var entry in archive.Entries)
        {
            ct.ThrowIfCancellationRequested();
            if (entry.IsDirectory) continue;
            var target = SafePath(destination, entry.Key ?? "");
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            var expectedSize = entry.Size;
            var expectedCrc = entry.Crc;
            using var input = entry.OpenEntryStream();
            using var output = File.Create(target);
            var buffer = new byte[81920];
            long written = 0;
            uint crc = uint.MaxValue;
            int count;
            while ((count = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                ct.ThrowIfCancellationRequested();
                written += count; total += count;
                if (written > expectedSize || total > 16L * 1024 * 1024 * 1024) throw new InvalidDataException("Ukuran ekstraksi bypass tidak sesuai metadata.");
                for (var i = 0; i < count; i++) crc = CrcTable[(crc ^ buffer[i]) & 255] ^ (crc >> 8);
                output.Write(buffer, 0, count);
            }
            if (written != expectedSize || (!entry.IsEncrypted || expectedCrc != 0) && ~crc != (uint)expectedCrc)
                throw new InvalidDataException("ZIP bypass rusak atau CRC tidak cocok.");
        }
    }

    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint i = 0; i < table.Length; i++)
        {
            var value = i;
            for (var bit = 0; bit < 8; bit++) value = (value >> 1) ^ ((value & 1) != 0 ? 0xedb88320u : 0);
            table[i] = value;
        }
        return table;
    }

    // Drain both pipes while waiting, with fixed-size buffers. Never log passwords or raw child output.
    internal static async Task RunProcessAsync(ProcessStartInfo start, TimeSpan timeout, CancellationToken ct)
    {
        using var process = Process.Start(start) ?? throw new IOException("UnRAR tidak dapat dijalankan.");
        try { process.PriorityClass = ProcessPriorityClass.BelowNormal; }
        catch (InvalidOperationException) { }
        catch (System.ComponentModel.Win32Exception) { }
        process.StandardInput.Close();
        var stdout = DrainAsync(process.StandardOutput);
        var stderr = DrainAsync(process.StandardError);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(timeout);
        try { await process.WaitForExitAsync(deadline.Token).ConfigureAwait(false); }
        catch (OperationCanceledException)
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync().ConfigureAwait(false);
            await Task.WhenAll(stdout, stderr).ConfigureAwait(false);
            if (ct.IsCancellationRequested) throw;
            throw new TimeoutException("Ekstraksi melewati batas waktu. Periksa disk dan ulangi bypass.");
        }
        await Task.WhenAll(stdout, stderr).ConfigureAwait(false);
        if (process.ExitCode != 0)
            throw new IOException(process.ExitCode switch
            {
                11 => "Password arsip bypass tidak cocok (UnRAR 11).",
                3 => "Arsip bypass rusak atau CRC tidak cocok (UnRAR 3).",
                5 => "File game tidak dapat ditulis. Tutup game dan periksa ruang disk (UnRAR 5).",
                8 => "Memori untuk ekstraksi tidak cukup. Tutup aplikasi lain lalu ulangi bypass (UnRAR 8).",
                1 => "UnRAR menghasilkan peringatan; bypass belum dinyatakan berhasil (UnRAR 1).",
                _ => $"Ekstraksi bypass gagal (UnRAR {process.ExitCode})."
            });
    }

    private static async Task DrainAsync(StreamReader reader)
    {
        var buffer = new char[4096];
        while (await reader.ReadAsync(buffer).ConfigureAwait(false) != 0) { }
    }
}
