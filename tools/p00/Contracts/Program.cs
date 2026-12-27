using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using NexaPlay.Contracts.Services;
using NexaPlay.Core.Constants;
using NexaPlay.Core.Enums;
using NexaPlay.Core.Helpers;
using NexaPlay.Core.Models;
using NexaPlay.Infrastructure.Services;

internal static partial class Program
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    private static string Repo = "";
    private static string Sandbox = "";
    private static readonly string[] Cultures = ["", "en-US", "id-ID", "tr-TR"];
    private sealed record Input(string Id, string Operation, string Culture, JsonElement Arguments);
    private sealed record Case(string Id, string Operation, string Culture, JsonElement Arguments, JsonElement Expected);
    private static T Read<T>(JsonElement value) => value.Deserialize<T>(Json)!;
    private static JsonElement Element(object? value) => JsonSerializer.SerializeToElement(value, Json);
    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    public static async Task<int> Main(string[] args)
    {
        try
        {
            if (args.Length == 2 && args[0] == "--ipc-child")
                return NexaPlay.Infrastructure.Platform.NativeOperationProcess.RunHelper(args[1], DispatchFixture, requireAdministrator: false);
            Repo = Directory.GetCurrentDirectory();
            while (!File.Exists(Path.Combine(Repo, "NexaPlay.SelfCheck", "NexaPlay.SelfCheck.csproj")))
                Repo = Directory.GetParent(Repo)?.FullName ?? throw new InvalidOperationException("Run inside the repository.");
            Sandbox = Path.Combine(Path.GetTempPath(), "nexaplay-p00-contracts-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Sandbox);
            AppConstants.AppDataPath = Sandbox;
            string? Option(string name) { var i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
            var fixture = Path.Combine(Repo, "NexaPlay.SelfCheck", "Fixtures", "Migration", "contracts-v2.jsonl");
            if (args.Contains("--record"))
            {
                var target = Option("--record") ?? fixture;
                if (target.StartsWith("--")) target = fixture;
                if (File.Exists(target)) throw new InvalidOperationException("Recording refuses to overwrite an existing oracle. Choose a new explicit path after reviewing changes.");
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(target))!);
                using var output = new StreamWriter(target, false, new UTF8Encoding(false));
                var count = 0;
                foreach (var input in Inputs())
                {
                    var expected = await Evaluate(input);
                    await output.WriteLineAsync(JsonSerializer.Serialize(new Case(input.Id, input.Operation, input.Culture, input.Arguments, expected), Json));
                    count++;
                }
                Console.WriteLine($"Recorded {count} C# oracle cases.");
            }
            else if (args.Contains("--verify"))
            {
                var target = Option("--verify") ?? fixture;
                if (target.StartsWith("--")) target = fixture;
                var before = Hash(await File.ReadAllBytesAsync(target));
                var count = 0;
                foreach (var line in await File.ReadAllLinesAsync(target))
                {
                    var item = JsonSerializer.Deserialize<Case>(line, Json)!;
                    var actual = await Evaluate(new(item.Id, item.Operation, item.Culture, item.Arguments));
                    if (actual.GetRawText() != item.Expected.GetRawText())
                        throw new InvalidOperationException($"Mismatch {item.Id}: expected {item.Expected}, actual {actual}");
                    count++;
                }
                if (before != Hash(await File.ReadAllBytesAsync(target))) throw new InvalidOperationException("Oracle changed during verification.");
                VerifyManifest();
                Console.WriteLine($"Verified {count} frozen C# cases; corpus SHA256 {before}; source/fixture manifest verified.");
            }
            else if (Option("--benchmark") is { } output)
            {
                await Benchmark(Option("--seed") ?? Path.Combine(Repo, "NexaPlay", "data", "catalog", "catalog_seed.sqlite"), output);
            }
            else throw new ArgumentException("Use --record [new.jsonl], --verify [existing.jsonl], or --benchmark output.json [--seed seed.sqlite].");
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (!string.IsNullOrEmpty(Sandbox) && Directory.Exists(Sandbox)) Directory.Delete(Sandbox, true);
        }
    }

    private static IEnumerable<Input> Inputs()
    {
        var cases = new List<Input>();
        void Add(string op, object? a, string culture = "") => cases.Add(new($"{op}-{cases.Count + 1:D4}", op, culture, Element(a)));
        foreach (var culture in Cultures)
        foreach (string? text in new string?[] { null, "", " \t\r\n", "CAFÉ déjà vu", "Cafe\u0301", "İ I ı i", "Straße Æ Œ", "Tom’s `Game´", "A_B--C", "中文 日本語", "🎮Game👨‍👩‍👧", "𝔘𝔫𝔦𝔠𝔬𝔡𝔢 𐐀", "\u00a0A\u2003B", "क़िला", "a\u200db", "Ａ１２", "\u0000x" }) Add("normalize", new { text }, culture);
        // Store invalid UTF-16 as numeric code units, so JSON does not repair it before replay.
        Add("normalize-units", new { units = new[] { 0xD800, 65 } });
        Add("normalize-units", new { units = new[] { 0xDC00 } });
        foreach (string? id in new string?[] { null, "", "STEAM-SHARING", "steam-sharing-akun", "steam-sharing-third-party", " steam-sharing", "steam-sharing-İ" }) Add("category-id", new { id });
        foreach (var category in Enum.GetValues<GameCategory>())
        foreach (var denuvo in new[] { false, true })
        foreach (var thirdParty in new[] { false, true })
            Add("category-match", new { entry = new FixEntry { AppId = 42, Category = category, HasDenuvo = denuvo, RequiresThirdParty = thirdParty }, ids = new[] { "steam-sharing", "STEAM-SHARING-AKUN", "steam-sharing-third-party", "other" } });
        foreach (var baseValue in new[] { false, true })
        foreach (var member in new[] { false, true })
        foreach (var runtime in new bool?[] { null, false, true }) Add("protection", new { baseValue, member, runtime });
        FixEntry Fix(int id, int? target = null, GameCategory cat = GameCategory.Other, string title = "fixture") => new() { AppId = id, TargetAppId = target, Category = cat, Title = title };
        foreach (var appid in new[] { -1, 0, 42, 77, 99 })
        foreach (var order in new[] { false, true })
        {
            var fixes = new[] { Fix(77, 42, title: "target-first"), Fix(42, title: "direct-first"), Fix(42, title: "direct-second"), Fix(99, 42, GameCategory.SteamSharing, "steam-in-wrong-list") };
            if (order) Array.Reverse(fixes);
            Add("availability", new { appid, fixes, steam = new[] { Fix(42, null, GameCategory.SteamSharing, "account-first"), Fix(42, null, GameCategory.SteamAccount, "account-second") } });
        }
        foreach (var route in Enum.GetValues<GameAvailabilityRoute>())
        foreach (var denuvo in new[] { false, true })
        foreach (var adding in new[] { false, true }) Add("next-step", new { route, denuvo, adding });
        foreach (string? title in new string?[] { null, "", " ", "App 42", " app 42 ", "42", "App 42 · Synthetic", "Full Game" })
        foreach (string? poster in new string?[] { null, "", " ", "NO CONTENT", "no content", "https://example.invalid/cover" })
        foreach (var access in new[] { false, true }) Add("fix-domain", new { entry = new FixEntry { AppId = 42, TargetAppId = 77, Title = title!, PosterUrl = poster, Category = GameCategory.SteamSharing, SharingAppAccess = access ? new("https://example.invalid", "synthetic-access", "synthetic-account") : null } });
        foreach (string? tier in new string?[] { null, "", " ", "premium", "PREMIUM", "standard", " premium " })
        foreach (var price in new[] { -1, 0, 134999, 135000, 135001 }) Add("game-domain", new { game = new GameEntry { AppId = 42, CatalogTier = tier, PriceNormalized = price, Developers = ["second", "first"], Publishers = [], Publisher = "fallback", LibraryCapsuleUrl = " ", HeaderImageUrl = "https://example.invalid/header" } });
        var hex = new string('A', 64);
        var good = JsonSerializer.Serialize(new { schema = 1, revision = "  r1  ", files = new Dictionary<string, object> { ["b.json"] = new { url = "https://EXAMPLE.invalid/b.json", size = 2, sha256 = hex }, ["a.json"] = new { url = "https://example.invalid/a.json", size = 1, sha256 = hex } } });
        foreach (string? document in new string?[] { null, "", "{", "[]", "null", "{}", good, good.Replace("https:", "http:"), good.Replace("\"size\":2", "\"size\":0"), good.Replace("\"schema\":1", "\"schema\":2"), good.Replace(hex, "bad"), good.Replace("\"b.json\"", "\"A.JSON\""), good.Replace("\"size\":2", "\"size\":9223372036854775808"), good.Replace("\"schema\":1", "\"schema\":\"1\"") })
            Add("manifest", new { document, allowed = new[] { "a.json", "b.json" }, local = new Dictionary<string, CatalogFileState> { ["a.json"] = new(1, hex.ToLowerInvariant()) } });
        Add("manifest", new { document = good, allowed = Array.Empty<string>(), local = new Dictionary<string, CatalogFileState>() });
        Add("manifest", new { document = good, allowed = (string[]?)null, local = new Dictionary<string, CatalogFileState>() });
        Add("catalog-transaction", new { schema = 1 });
        Add("catalog-transaction", new { schema = 2 });
        foreach (var (op, arguments) in ExtraInputs()) Add(op, arguments);
        return cases;
    }

    private static async Task<JsonElement> Evaluate(Input input)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(input.Culture);
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(input.Culture);
        var a = input.Arguments;
        try
        {
            object? value = input.Operation switch
            {
                "normalize" => a.GetProperty("text").GetString()!.NormalizeForSearch(),
                "normalize-units" => new string(Read<int[]>(a.GetProperty("units")).Select(x => (char)x).ToArray()).NormalizeForSearch(),
                "category-id" => SteamSharingCategories.IsSteamCategory(a.GetProperty("id").GetString()),
                "category-match" => Read<string[]>(a.GetProperty("ids")).Select(id => new { id, matches = SteamSharingCategories.Matches(Read<FixEntry>(a.GetProperty("entry")), id) }).ToArray(),
                "protection" => CatalogProtectionResolver.Resolve(a.GetProperty("baseValue").GetBoolean(), a.GetProperty("member").GetBoolean(), Read<bool?>(a.GetProperty("runtime"))),
                "availability" => Availability(a),
                "next-step" => new GameAvailability(Read<GameAvailabilityRoute>(a.GetProperty("route")), null).NextStep(a.GetProperty("denuvo").GetBoolean(), a.GetProperty("adding").GetBoolean()).ToString(),
                "fix-domain" => FixDomain(Read<FixEntry>(a.GetProperty("entry"))),
                "game-domain" => GameDomain(Read<GameEntry>(a.GetProperty("game"))),
                "manifest" => Manifest(a),
                "catalog-transaction" => await CatalogScenario(a.GetProperty("schema").GetInt32()),
                "identity" => Identity(a),
                "quota" => await Quota(a),
                "journal" => Journal(a),
                "archive" => Archive(a),
                "feed" => Feed(a),
                "feed-refresh" => await FeedRefresh(a),
                "ipc" => await Ipc(a),
                _ => throw new InvalidOperationException("Unknown operation " + input.Operation)
            };
            return Element(new { value });
        }
        catch (Exception e) { return Element(new { errorType = e.GetType().FullName, message = e.Message.Replace(Sandbox, "<sandbox>", StringComparison.OrdinalIgnoreCase) }); }
    }

    private static object Availability(JsonElement a)
    {
        var id = a.GetProperty("appid").GetInt32();
        var fixes = Read<FixEntry[]>(a.GetProperty("fixes")); var steam = Read<FixEntry[]>(a.GetProperty("steam"));
        var result = GameAvailabilityRules.Resolve(id, fixes, steam);
        return new { route = result.Route.ToString(), selected = result.Entry?.Title, find = BypassAppIdRules.Find(fixes, id)?.Title, matches = fixes.Select(e => BypassAppIdRules.Matches(e, id)).ToArray(), available = BypassAppIdRules.HasAvailableRoute(id, fixes, steam) };
    }
    private static object FixDomain(FixEntry entry)
    {
        var copy = entry.CopyForListing("https://example.invalid/copied", true);
        return new { entry.EffectiveTargetAppId, entry.IsSteamType, entry.IsAppIdOnly, entry.HasPopularCover, entry.HasAccountLabel, entry.ShowSteamSharingBadge, entry.ShowAktivasiOfflineBadge, copied = new { copy.AppId, copy.TargetAppId, copy.PosterUrl, copy.IsPremium, copy.Title, copy.SharingAppAccess, sameFiles = ReferenceEquals(entry.Files, copy.Files), sameAccess = ReferenceEquals(entry.SharingAppAccess, copy.SharingAppAccess) } };
    }
    private static object GameDomain(GameEntry g) => new { g.IsPremium, g.HasDenuvo, g.DeveloperDisplay, g.PublisherDisplay, g.PopularCoverImageUrl, g.HasPopularCover };
    private static object? Manifest(JsonElement a)
    {
        var allowed = Read<string[]?>(a.GetProperty("allowed"));
        var result = CatalogManifestRules.Parse(a.GetProperty("document").GetString()!, allowed is null ? null! : new HashSet<string>(allowed, StringComparer.OrdinalIgnoreCase));
        if (result is null) return null;
        return new { result.Schema, result.Revision, files = result.Files.Values.ToArray(), changed = CatalogManifestRules.SelectChangedFiles(result, Read<Dictionary<string, CatalogFileState>>(a.GetProperty("local"))) };
    }

    private static async Task<object> CatalogScenario(int schema)
    {
        var root = Path.Combine(Sandbox, "scenario-" + schema); Directory.CreateDirectory(root);
        var seed = Path.Combine(root, "seed.sqlite");
        await using (var connection = new SqliteConnection($"Data Source={seed};Pooling=False"))
        {
            await connection.OpenAsync(); await using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE catalog_meta(key TEXT PRIMARY KEY,value TEXT NOT NULL);
                INSERT INTO catalog_meta VALUES('catalog_version','1'),('schema_version','1');
                CREATE TABLE games(appid INTEGER PRIMARY KEY,name TEXT NOT NULL,normalized_name TEXT NOT NULL,library_capsule TEXT,genre TEXT NOT NULL,price_normalized INTEGER NOT NULL,price_display TEXT NOT NULL,protection INTEGER NOT NULL CHECK(protection IN(0,1)),tier TEXT NOT NULL CHECK(tier IN('standard','premium')),pc_requirements TEXT NOT NULL);
                INSERT INTO games VALUES(42,'Café Synthetic','cafe synthetic','https://example.invalid/c','["Action"]',135000,'synthetic',1,'premium','{}'),(77,'Delete Synthetic','delete synthetic',NULL,'[]',0,'synthetic',0,'standard','{}');
                """;
            await command.ExecuteNonQueryAsync();
        }
        var repository = new SqliteCatalogRepository(new CatalogBootstrapService(new SilentLog(), seed, Path.Combine(root, "runtime.sqlite")));
        var query = new CatalogQuery("cafe", null, null, [], false, 0, 20, 20261209);
        var before = await repository.QueryAsync(query);
        await repository.ReplaceRuntimeOverridesAsync(new Dictionary<int, CatalogRuntimeOverride> { [42] = new(Protection: false, Tier: "standard", RequiresThirdParty: true) });
        var overridden = await repository.GetByAppIdAsync(42);
        var listing = (await repository.GetListingIndexByAppIdsAsync([42]))[42];
        await repository.ApplyPatchAsync(new(schema, 1, 2, [new(99, "New Synthetic", "new synthetic", null, "[]", 0, "synthetic", false, "standard", "{}", true, false)], [77, 77]));
        string? mismatch = null;
        try { await repository.ApplyPatchAsync(new(schema, 1, 2, [], [])); } catch (InvalidDataException e) { mismatch = e.Message; }
        return new { before = new { before.TotalCount, ids = before.Items.Select(x => x.AppId).ToArray() }, overridden = GameDomain(overridden!), listing, version = await repository.GetVersionAsync(), deleted = await repository.GetByAppIdAsync(77) is null, inserted = (await repository.GetByAppIdAsync(99))?.Name, mismatch, inputOrder = (await repository.GetByAppIdsAsync([99, 42, 99, -1])).Select(x => x.AppId).ToArray() };
    }

    private static void VerifyManifest()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Repo, "NexaPlay.SelfCheck", "Fixtures", "Migration", "fixture-manifest.json")));
        foreach (var file in doc.RootElement.GetProperty("files").EnumerateArray())
        {
            var path = file.GetProperty("path").GetString()!;
            if (Hash(File.ReadAllBytes(Path.Combine(Repo, path))) != file.GetProperty("sha256").GetString())
                throw new InvalidOperationException("Oracle/input fingerprint drift: " + path + ". Review it and issue a new manifest revision explicitly.");
        }
    }

    private static async Task Benchmark(string seed, string output)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var originalHash = Hash(await File.ReadAllBytesAsync(seed));
        var privateSeed = Path.Combine(Sandbox, "benchmark-seed.sqlite"); File.Copy(seed, privateSeed);
        var runtime = Path.Combine(Sandbox, "benchmark-runtime.sqlite");
        var repository = new SqliteCatalogRepository(new CatalogBootstrapService(new SilentLog(), privateSeed, runtime));
        await repository.GetVersionAsync();
        int rows; int exactAppId; string genre;
        await using (var connection = new SqliteConnection($"Data Source={runtime};Mode=ReadOnly;Pooling=False"))
        {
            await connection.OpenAsync(); await using var command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM games"; rows = Convert.ToInt32(await command.ExecuteScalarAsync());
            command.CommandText = "SELECT appid FROM games ORDER BY appid LIMIT 1"; exactAppId = Convert.ToInt32(await command.ExecuteScalarAsync());
            command.CommandText = "SELECT genre FROM games WHERE genre != '[]' ORDER BY appid LIMIT 1";
            genre = JsonSerializer.Deserialize<string[]>(Convert.ToString(await command.ExecuteScalarAsync()) ?? "[]")?.FirstOrDefault() ?? "Action";
        }
        CatalogQuery Query(string search = "", bool? premium = null, bool? protection = null, string[]? genres = null, bool floor = false) => new(search, premium, protection, genres ?? [], floor, 0, 48, 20261209);
        var queries = new (string id, CatalogQuery query)[] { ("default", Query(floor: true)), ("premium", Query(premium: true)), ("standard", Query(premium: false)), ("denuvo", Query(protection: true)), ("genre", Query(genres: [genre])), ("combined", Query(premium: true, protection: true, genres: [genre])), ("exactappid", Query(exactAppId.ToString(CultureInfo.InvariantCulture))), ("substring", Query("war")) };
        var results = new List<object>();
        foreach (var (id, query) in queries)
        {
            for (var i = 0; i < 3; i++) await repository.QueryAsync(query);
            var times = new List<double>(); CatalogPage? page = null; string? fingerprint = null;
            for (var i = 0; i < 30; i++)
            {
                var start = Stopwatch.GetTimestamp(); page = await repository.QueryAsync(query); times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                var current = Hash(JsonSerializer.SerializeToUtf8Bytes(new { page.TotalCount, items = page.Items.Select(g => new { g.AppId, g.Name, g.Genre, g.PriceNormalized, g.PriceDisplay, g.Protection, g.CatalogTier, g.LibraryCapsuleUrl }).ToArray() }));
                if (fingerprint is not null && current != fingerprint) throw new InvalidOperationException("Nondeterministic query output: " + id);
                fingerprint = current;
            }
            var sorted = times.Order().ToArray();
            results.Add(new { id, query, iterations = 30, warmup = 3, medianMs = (sorted[14] + sorted[15]) / 2, p95Ms = sorted[(int)Math.Ceiling(.95 * sorted.Length) - 1], totalCount = page!.TotalCount, returnedRows = page.Items.Count, resultSha256 = fingerprint, samplesMs = times });
        }
        if (originalHash != Hash(await File.ReadAllBytesAsync(seed))) throw new InvalidOperationException("Original seed changed.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        await File.WriteAllTextAsync(output, JsonSerializer.Serialize(new { schema = "nexaplay/p00-query-baseline@1", recordedAtUtc = DateTimeOffset.UtcNow, configuration = "Release", runtime = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription, os = System.Runtime.InteropServices.RuntimeInformation.OSDescription, architecture = System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString(), logicalProcessors = Environment.ProcessorCount, seedBytes = new FileInfo(seed).Length, seedSha256 = originalHash, rows, catalogVersion = await repository.GetVersionAsync(), orderSeed = 20261209, note = "Repository timing only; warmed OS/SQLite caches; no UI/startup/RAM measurement. denuvo case uses actual Protection query flag. Full seed stays local and every operation uses a disposable copy.", thresholds = new { startupMedianRatio = 1.10, queryP95Ratio = 1.10, processTreeRamRatio = 1.15, exactBehavior = true }, queries = results }, new JsonSerializerOptions(Json) { WriteIndented = true }));
        Console.WriteLine($"Benchmarked {queries.Length} queries x 30 measured + 3 warmup on {rows} rows; original seed unchanged.");
    }

    private sealed class SilentLog : IAppLogService
    {
        public event EventHandler<string>? LogAppended { add { } remove { } }
        public void Log(string message) { }
        public void Log(string category, string message) { }
        public IReadOnlyList<string> GetRecentLogs(int count = 200) => [];
        public Task<string> GetFullLogAsync() => Task.FromResult("");
        public void Clear() { }
    }
}
