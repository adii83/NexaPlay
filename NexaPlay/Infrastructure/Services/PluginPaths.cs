using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace NexaPlay.Infrastructure.Services;

internal static class PluginPaths
{
    internal static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true, WriteIndented = true };
    internal static string Safe(string path)
    {
        var full = Path.GetFullPath(path);
        for (string? item = full; !string.IsNullOrEmpty(item); item = Path.GetDirectoryName(item))
            if ((File.Exists(item) || Directory.Exists(item)) && (File.GetAttributes(item) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Lokasi plugin tidak boleh berupa symbolic link.");
        return full;
    }
    internal static string Under(string root, string relative)
    {
        if (string.IsNullOrWhiteSpace(relative) || relative.Contains('\\') || relative.Contains(':') ||
            relative.Split('/').Any(p => p.Length == 0 || p is "." or ".." || p.EndsWith('.') || p.EndsWith(' ') ||
                p.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                System.Text.RegularExpressions.Regex.IsMatch(p, "^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(\\.|$)", System.Text.RegularExpressions.RegexOptions.IgnoreCase)))
            throw new IOException("Lokasi komponen tidak valid.");
        var full = Safe(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));
        if (!full.StartsWith(Path.GetFullPath(root).TrimEnd('\\', '/') + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Lokasi komponen keluar dari folder plugin.");
        return full;
    }
    internal static string SteamId(string steam) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(steam).TrimEnd('\\').ToUpperInvariant())))[..20];
    internal static string LuaRoot(string root, string steam) => Path.Combine(root, "suspended-lua", SteamId(steam));
    internal static string Hash(string path)
    {
        using var input = File.OpenRead(Safe(path));
        return Convert.ToHexString(SHA256.HashData(input)).ToLowerInvariant();
    }
    internal static string ReadText(string path, int maxBytes = 4 * 1024 * 1024)
    {
        Safe(path);
        if (new FileInfo(path).Length > maxBytes) throw new IOException("Ukuran data plugin tidak valid.");
        return File.ReadAllText(path);
    }
    internal static T Read<T>(string path, int maxBytes = 4 * 1024 * 1024) where T : new() => File.Exists(Safe(path))
        ? JsonSerializer.Deserialize<T>(ReadText(path, maxBytes), Json) ?? throw new IOException("Data plugin tidak valid.") : new();
    internal static void Write<T>(string path, T value)
    {
        Safe(path); Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = Safe(path + ".tmp");
        File.WriteAllText(temp, JsonSerializer.Serialize(value, Json), new UTF8Encoding(false));
        if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
    }
    internal static IEnumerable<string> Files(string root, int limit = 20000)
    {
        if (!Directory.Exists(Safe(root))) yield break;
        var pending = new Stack<string>(); pending.Push(root); var count = 0;
        while (pending.TryPop(out var directory))
            foreach (var path in Directory.EnumerateFileSystemEntries(Safe(directory)))
            {
                Safe(path);
                if (++count > limit) throw new IOException("Terlalu banyak file plugin. Periksa folder Lua.");
                if (Directory.Exists(path)) pending.Push(path); else yield return path;
            }
    }
}
