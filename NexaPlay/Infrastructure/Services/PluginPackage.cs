using System.IO.Compression;
using System.Net.Http;
using System.Text.Json.Serialization;

namespace NexaPlay.Infrastructure.Services;

internal sealed class PluginPackage
{
    public int Schema { get; set; }
    public string Version { get; set; } = "";
    public PluginAsset Package { get; set; } = new();
    [JsonPropertyName("managed_files")] public Dictionary<string, string> Managed { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    [JsonPropertyName("bootstrap_files")] public Dictionary<string, string> Bootstrap { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    [JsonPropertyName("file_groups")] public Dictionary<string, string> Groups { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    internal string Directory { get; set; } = "";
    internal static readonly string[] Required = ["initialize.ps1", "Deploy-Local.ps1", "dll/cloud_redirect.dll", "dll/cloud_redirect.dll.sha256"];
    internal string Group(string name) => Groups.TryGetValue(name, out var value) ? value : "shared";
    internal void Validate(string root)
    {
        if (Schema != 1 || !System.Version.TryParse(Version, out _) || Package.Asset != "steam-components.zip" ||
            !IsHash(Package.Sha256) || Managed.Count is < 1 or > 2048 || Bootstrap.Count != Required.Length ||
            Required.Any(n => !Bootstrap.ContainsKey(n))) throw new IOException("Paket plugin tidak valid.");
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, hash) in Managed.Concat(Bootstrap))
        {
            PluginPaths.Under(root, name);
            if (!names.Add(name) || !IsHash(hash) || name.Split('/').Any(p => p.StartsWith("unrar", StringComparison.OrdinalIgnoreCase)))
                throw new IOException("Daftar komponen plugin tidak valid.");
        }
        foreach (var name in Managed.Keys)
        {
            var first = name.Split('/')[0];
            if (new[] { "steam.exe", "config", "userdata", "steamapps", "appcache", "logs", "dll", "cloud_redirect", "cloud_redirect.dll", "opensteamtool.toml", "initialize.ps1", "Deploy-Local.ps1", "components-manifest.json", "manifest.json" }.Contains(first, StringComparer.OrdinalIgnoreCase) ||
                Group(name) is not ("shared" or "steam_games" or "cloud_fix")) throw new IOException("Lokasi atau kelompok komponen tidak valid.");
        }
        if (Groups.Keys.Any(n => !Managed.ContainsKey(n))) throw new IOException("Kelompok komponen tidak dikenal.");
    }
    internal void Verify()
    {
        Validate(Directory);
        foreach (var (name, hash) in Managed.Concat(Bootstrap))
            if (!string.Equals(PluginPaths.Hash(PluginPaths.Under(Directory, name)), hash, StringComparison.OrdinalIgnoreCase))
                throw new IOException("Komponen plugin gagal diverifikasi. Coba Cek Kesehatan kembali.");
        if (!string.Equals(PluginPaths.ReadText(PluginPaths.Under(Directory, "dll/cloud_redirect.dll.sha256"), 256).Trim(), Bootstrap["dll/cloud_redirect.dll"], StringComparison.OrdinalIgnoreCase))
            throw new IOException("Checksum CloudRedirect tidak cocok.");
    }
    private static bool IsHash(string value) => value is { Length: 64 } && value.All(Uri.IsHexDigit);
}
internal sealed class PluginAsset { public string Asset { get; set; } = ""; public string Sha256 { get; set; } = ""; }

internal sealed class PluginPackageSource
{
    internal const string ReleaseApi = "https://api.github.com/repos/adii83/steam-component/releases/latest";
    private readonly HttpClient _http;
    private readonly string _root;
    internal PluginPackageSource(string root, HttpClient http) { _root = root; _http = http; }
    internal PluginPackage? Cached()
    {
        var path = Path.Combine(_root, "current-package.json");
        if (!File.Exists(path)) return null;
        try { var pointer = PluginPaths.Read<PluginPackagePointer>(path); return Load(pointer.Id); }
        catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException or ArgumentException) { return null; }
    }
    internal PluginPackage? Candidate()
    {
        var path = Path.Combine(_root, "candidate-package.json");
        if (!File.Exists(path)) return null;
        try
        {
            var pointer = PluginPaths.Read<PluginPackagePointer>(path);
            var directory = PluginPaths.Under(Path.Combine(_root, "candidates"), pointer.Id);
            var package = PluginPaths.Read<PluginPackage>(Path.Combine(directory, "components-manifest.json"));
            package.Directory = directory; package.Validate(directory); return package;
        }
        catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException or ArgumentException) { return null; }
    }
    private PluginPackage Load(string id)
    {
        var directory = PluginPaths.Under(Path.Combine(_root, "packages"), id);
        var result = PluginPaths.Read<PluginPackage>(Path.Combine(directory, "components-manifest.json"));
        result.Directory = directory; result.Validate(directory); return result;
    }
    internal async Task<PluginPackage> RefreshAsync(CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, ReleaseApi);
        request.Headers.UserAgent.ParseAdd("NexaPlay-Plugin/1.0");
        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        var releaseBytes = await ReadBoundedAsync(response.Content, 512 * 1024, ct);
        using var release = System.Text.Json.JsonDocument.Parse(releaseBytes);
        if (release.RootElement.GetProperty("draft").GetBoolean() || release.RootElement.GetProperty("prerelease").GetBoolean())
            throw new IOException("Rilis plugin stabil belum tersedia.");
        var assets = release.RootElement.GetProperty("assets").EnumerateArray().ToArray();
        Uri Asset(string name)
        {
            var asset = assets.Single(a => a.GetProperty("name").GetString() == name);
            var uri = new Uri(asset.GetProperty("browser_download_url").GetString()!);
            if (uri.Scheme != "https" || !uri.AbsoluteUri.StartsWith("https://github.com/adii83/steam-component/releases/download/", StringComparison.Ordinal))
                throw new IOException("Sumber paket plugin tidak valid.");
            if (asset.TryGetProperty("url", out var api))
            {
                var endpoint = new Uri(api.GetString()!);
                if (!endpoint.AbsoluteUri.StartsWith("https://api.github.com/repos/adii83/steam-component/releases/assets/", StringComparison.Ordinal))
                    throw new IOException("Sumber asset plugin tidak valid.");
                return endpoint;
            }
            return uri;
        }
        async Task<HttpResponseMessage> Download(string name)
        {
            using var assetRequest = new HttpRequestMessage(HttpMethod.Get, Asset(name));
            assetRequest.Headers.UserAgent.ParseAdd("NexaPlay-Plugin/1.0");
            assetRequest.Headers.Accept.ParseAdd("application/octet-stream");
            return await _http.SendAsync(assetRequest, HttpCompletionOption.ResponseHeadersRead, ct);
        }
        using var manifestResponse = await Download("components-manifest.json");
        manifestResponse.EnsureSuccessStatusCode();
        var manifestBytes = await ReadBoundedAsync(manifestResponse.Content, 1024 * 1024, ct);
        var manifestAsset = assets.Single(a => a.GetProperty("name").GetString() == "components-manifest.json");
        if (manifestAsset.TryGetProperty("digest", out var publishedDigest) && publishedDigest.ValueKind == System.Text.Json.JsonValueKind.String &&
            publishedDigest.GetString() != "sha256:" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(manifestBytes)).ToLowerInvariant())
            throw new IOException("Manifest plugin gagal diverifikasi terhadap rilis GitHub.");
        var manifest = System.Text.Json.JsonSerializer.Deserialize<PluginPackage>(manifestBytes, PluginPaths.Json) ?? throw new IOException("Manifest plugin kosong.");
        manifest.Validate(_root);
        var manifestHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(manifestBytes)).ToLowerInvariant();
        var candidateId = manifest.Version + "-" + manifestHash[..16];
        var candidateDirectory = PluginPaths.Under(Path.Combine(_root, "candidates"), candidateId);
        System.IO.Directory.CreateDirectory(candidateDirectory);
        File.WriteAllBytes(PluginPaths.Safe(Path.Combine(candidateDirectory, "components-manifest.json")), manifestBytes);
        PluginPaths.Write(Path.Combine(_root, "candidate-package.json"), new PluginPackagePointer { Id = candidateId });
        var cached = Cached();
        if (cached is not null && System.Version.Parse(manifest.Version) < System.Version.Parse(cached.Version)) return cached;
        if (cached is not null && PluginPaths.Hash(Path.Combine(cached.Directory, "components-manifest.json")) == manifestHash)
            try { cached.Verify(); return cached; } catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException) { }
        var id = manifest.Version + "-" + manifestHash[..16];
        var directory = PluginPaths.Under(Path.Combine(_root, "packages"), id);
        var intact = false;
        if (File.Exists(Path.Combine(directory, "components-manifest.json")))
            try { Load(id).Verify(); intact = true; } catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException) { }
        if (!intact)
        {
            var staging = PluginPaths.Under(Path.Combine(_root, "packages"), ".stage-" + Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(staging);
            var zipPath = staging + ".zip";
            try
            {
            using var zipResponse = await Download("steam-components.zip");
            zipResponse.EnsureSuccessStatusCode();
            await using (var output = File.Create(zipPath))
            await using (var input = await zipResponse.Content.ReadAsStreamAsync(ct))
                await CopyBoundedAsync(input, output, 64L * 1024 * 1024, ct);
            if (!string.Equals(PluginPaths.Hash(zipPath), manifest.Package.Sha256, StringComparison.OrdinalIgnoreCase)) throw new IOException("Unduhan plugin tidak lengkap.");
            var hashes = manifest.Managed.Concat(manifest.Bootstrap).ToDictionary(p => p.Key, p => p.Value, StringComparer.OrdinalIgnoreCase);
            using (var archive = ZipFile.OpenRead(zipPath))
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase); long total = 0;
                foreach (var entry in archive.Entries)
                {
                    if (!hashes.ContainsKey(entry.FullName) || !seen.Add(entry.FullName) || entry.Length is <= 0 or > 64L * 1024 * 1024 || (total += entry.Length) > 256L * 1024 * 1024)
                        throw new IOException("Isi paket plugin tidak valid.");
                    var path = PluginPaths.Under(staging, entry.FullName); System.IO.Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    await using var input = entry.Open(); await using var output = File.Create(path);
                    await CopyBoundedAsync(input, output, entry.Length, ct);
                }
                if (seen.Count != hashes.Count) throw new IOException("Paket plugin tidak lengkap.");
            }
            File.Delete(zipPath);
            File.WriteAllBytes(Path.Combine(staging, "components-manifest.json"), manifestBytes);
            manifest.Directory = staging; manifest.Verify();
            // A prior interrupted extraction never becomes the current package.
            if (System.IO.Directory.Exists(directory)) directory += "-" + Guid.NewGuid().ToString("N");
            System.IO.Directory.Move(staging, directory); id = Path.GetFileName(directory);
            }
            finally
            {
                // Delete only our own unpromoted GUID staging directory, never a
                // package directory or the installed components/backups.
                if (File.Exists(PluginPaths.Safe(zipPath))) File.Delete(zipPath);
                var parent = Path.GetFullPath(Path.Combine(_root, "packages"));
                if (System.IO.Directory.Exists(staging) && Path.GetDirectoryName(Path.GetFullPath(staging))!.Equals(parent, StringComparison.OrdinalIgnoreCase) &&
                    Path.GetFileName(staging).StartsWith(".stage-", StringComparison.Ordinal) && PluginPaths.Files(staging).Count() <= 4096)
                    System.IO.Directory.Delete(PluginPaths.Safe(staging), true);
            }
        }
        var result = Load(id); result.Verify();
        PluginPaths.Write(Path.Combine(_root, "current-package.json"), new PluginPackagePointer { Id = id });
        return result;
    }
    private static async Task<byte[]> ReadBoundedAsync(HttpContent content, int limit, CancellationToken ct)
    { using var memory = new MemoryStream(); await using var input = await content.ReadAsStreamAsync(ct); await CopyBoundedAsync(input, memory, limit, ct); return memory.ToArray(); }
    internal static async Task CopyBoundedAsync(Stream input, Stream output, long limit, CancellationToken ct)
    {
        var buffer = new byte[81920]; long total = 0; int read;
        while ((read = await input.ReadAsync(buffer, ct)) > 0)
        { if ((total += read) > limit) throw new IOException("Ukuran paket plugin melebihi batas."); await output.WriteAsync(buffer.AsMemory(0, read), ct); }
    }
    private sealed class PluginPackagePointer { public string Id { get; set; } = ""; }
}
