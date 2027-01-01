using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using NexaPlay.Core.Enums;
using NexaPlay.Core.Helpers;
using NexaPlay.Core.Models;
using NexaPlay.Infrastructure.Persistence;
using NexaPlay.Infrastructure.Platform;
using NexaPlay.Infrastructure.Services;

internal static partial class Program
{
    private static IEnumerable<(string, object)> ExtraInputs()
    {
        foreach (string? username in new string?[] { null, " Fixture_User ", "fixture_user", "İUSER" })
            yield return ("identity", new { entry = new FixEntry { AppId = 101, Username = username, Category = GameCategory.SteamSharing }, origins = new[] { "https://sharing.nexaplay.local", "https://sharing.nexaplay.local:444", "https://sharing.nexaplay.local.evil.test", "https://user@sharing.nexaplay.local", "https://sharing.nexaplay.local/path" } });
        yield return ("quota", new { username = " Fixture_User ", equivalent = "fixture_user", parallel = 8, initialTime = "2026-12-03T01:00:00+07:00", cooldownSeconds = 300, dailyLimit = 3, reset = "2026-12-04T00:00:00+07:00" });
        foreach (var cancel in new[] { false, true })
            yield return ("journal", new { appid = 42, initial = new Dictionary<string, string> { ["payload.txt"] = "original fixture bytes" }, staged = new Dictionary<string, string> { ["payload.txt"] = "replacement fixture bytes", ["new.txt"] = "new fixture bytes" }, cancelAfterFirstWrite = cancel });
        foreach (var (filename, password) in new[] { ("plain.rar", "online-fix.me"), ("default.rar", "online-fix.me"), ("default-headers.rar", "online-fix.me"), ("default-aes.zip", "online-fix.me"), ("custom-headers.rar", "adi83geel"), ("custom-headers.7z", "adi83geel"), ("default.rar", "synthetic-wrong-password"), ("custom-headers.7z", "synthetic-wrong-password") })
            yield return ("archive", new { appid = 42, fixture = "NexaPlay.SelfCheck/Fixtures/OnlineFix/" + filename, password });
        var valid = """[{"appid":42,"files":[{"filename":"fix.rar","gdrive_id":"fixture_drive_id_42"}]}]""";
        foreach (var body in new[] { valid, "[]", "{}", valid.Replace("42,", "0,"), valid.Replace("fix.rar", "../fix.rar"), valid.Replace("fixture_drive_id_42", "short"), valid[..^1] + "," + valid[1..], valid.Replace("\"files\"", "\"password\":123,\"files\"") })
            yield return ("feed", new { body });
        yield return ("feed-refresh", new { body = valid, invalidBody = "{}", advanceMinutes = 11 });
        foreach (var kind in new[] { "success", "start", "start-cache", "permission", "locked", "wait" })
            yield return ("ipc", new { kind, payload = new { fixture = true, answer = 42 }, cancel = kind == "wait" });
    }

    private static object Identity(JsonElement a) => new { reference = SteamSharingNativeRules.Reference(Read<FixEntry>(a.GetProperty("entry"))), origins = Read<string[]>(a.GetProperty("origins")).Select(value => new { value, allowed = SteamSharingNativeRules.IsOrigin(value) }).ToArray() };
    private static async Task<object> Quota(JsonElement a)
    {
        var path = Path.Combine(Sandbox, "quota.json");
        var now = DateTimeOffset.Parse(a.GetProperty("initialTime").GetString()!, System.Globalization.CultureInfo.InvariantCulture);
        var store = new AccountReportLimitStore(path, () => now); var calls = 0;
        Task<AccountReportResult> Send(CancellationToken ct) { calls++; return Task.FromResult(new AccountReportResult(true, "Sent", "Synthetic fixture")); }
        var user = a.GetProperty("username").GetString()!; var equivalent = a.GetProperty("equivalent").GetString()!;
        var parallel = await Task.WhenAll(Enumerable.Range(0, a.GetProperty("parallel").GetInt32()).Select(_ => store.ExecuteAsync(user, Send)));
        var immediate = await store.ExecuteAsync(equivalent, Send);
        now = now.AddSeconds(a.GetProperty("cooldownSeconds").GetInt32());
        var boundary = await new AccountReportLimitStore(path, () => now).ExecuteAsync(equivalent, Send);
        now = now.AddMinutes(5); var third = await store.ExecuteAsync(equivalent, Send);
        now = now.AddMinutes(5); var fourth = await store.ExecuteAsync(equivalent, Send);
        now = DateTimeOffset.Parse(a.GetProperty("reset").GetString()!, System.Globalization.CultureInfo.InvariantCulture);
        var reset = await store.ExecuteAsync(equivalent, Send);
        var persisted = JsonDocument.Parse(File.ReadAllText(path)).RootElement.Clone();
        var failed = new AccountReportLimitStore(Path.Combine(Sandbox, "quota-failure.json"), () => now);
        var rejected = await failed.ExecuteAsync(user, _ => Task.FromResult(new AccountReportResult(false, "Rejected", "Synthetic rejection")));
        var retry = await failed.ExecuteAsync(user, Send);
        var uncertain = new AccountReportLimitStore(Path.Combine(Sandbox, "quota-unknown.json"), () => now);
        await uncertain.ExecuteAsync(user, _ => Task.FromResult(new AccountReportResult(false, "Unknown", "Synthetic uncertainty", DeliveryUncertain: true)));
        var reserved = await uncertain.ExecuteAsync(user, Send);
        return new { parallel, immediate, boundary, third, fourth, reset, calls, persisted, rejected, retry, reserved };
    }

    private static object Tree(string root) => Directory.Exists(root) ? Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).OrderBy(p => Path.GetRelativePath(root, p), StringComparer.Ordinal).Select(p => new { path = Path.GetRelativePath(root, p).Replace('\\', '/'), sha256 = Hash(File.ReadAllBytes(p)), bytesBase64 = Convert.ToBase64String(File.ReadAllBytes(p)) }).ToArray() : [];
    private static object Journal(JsonElement a)
    {
        var cancel = a.GetProperty("cancelAfterFirstWrite").GetBoolean(); var root = Path.Combine(Sandbox, "journal-" + cancel); var staging = root + "-staging";
        Directory.CreateDirectory(root); Directory.CreateDirectory(staging);
        foreach (var entry in Read<Dictionary<string, string>>(a.GetProperty("initial"))) File.WriteAllText(Path.Combine(root, entry.Key), entry.Value, new UTF8Encoding(false));
        foreach (var entry in Read<Dictionary<string, string>>(a.GetProperty("staged"))) File.WriteAllText(Path.Combine(staging, entry.Key), entry.Value, new UTF8Encoding(false));
        using var cancellation = new CancellationTokenSource(); string? error = null;
        try { OnlineFixFileTransaction.Install(root, staging, a.GetProperty("appid").GetInt32(), _ => { if (cancel) cancellation.Cancel(); }, cancellation.Token); }
        catch (OperationCanceledException e) { error = e.GetType().FullName; }
        var installed = Tree(root); var hasTransaction = OnlineFixFileTransaction.HasTransaction(root, 42);
        OnlineFixFileTransaction.Remove(root, 42, default);
        return new { error, installed, hasTransaction, removed = Tree(root), remainingTransaction = OnlineFixFileTransaction.HasTransaction(root, 42) };
    }

    private static object Archive(JsonElement a)
    {
        var staging = Path.Combine(Sandbox, "archive-" + Guid.NewGuid().ToString("N"));
        var progress = new List<object>();
        try
        {
            OnlineFixFileTransaction.Extract([Path.Combine(Repo, a.GetProperty("fixture").GetString()!)], staging, a.GetProperty("appid").GetInt32(), (index, path) => progress.Add(new { index, path }), default, a.GetProperty("password").GetString()!);
            return new { success = true, files = Tree(staging), progress, errorType = (string?)null, message = (string?)null };
        }
        catch (Exception e) { return new { success = false, files = Tree(staging), progress, errorType = e.GetType().FullName, message = e.Message.Replace(Sandbox, "<sandbox>", StringComparison.OrdinalIgnoreCase) }; }
    }
    private static object Feed(JsonElement a) => OnlineFixCatalogService.Parse(a.GetProperty("body").GetString()!).Select(e => new { appid = e.Key, e.Value.Files, e.Value.Password, e.Value.ArchivePassword }).ToArray();
    private static async Task<object> FeedRefresh(JsonElement a)
    {
        var clock = new FixtureClock(); var handler = new FixtureHttp(a.GetProperty("body").GetString()!, a.GetProperty("invalidBody").GetString()!);
        using var http = new HttpClient(handler); var cache = Path.Combine(Sandbox, "feed-cache.json");
        var service = new OnlineFixCatalogService(new SilentLog(), http, cache, clock);
        var first = await service.GetAsync(42); var knownGood = Hash(File.ReadAllBytes(cache));
        clock.Now = clock.Now.AddMinutes(a.GetProperty("advanceMinutes").GetInt32());
        string? error = null; try { await service.GetAsync(42); } catch (InvalidOperationException e) { error = e.Message; }
        return new { first, handler.Calls, error, cachePreserved = knownGood == Hash(File.ReadAllBytes(cache)), cache = JsonDocument.Parse(File.ReadAllText(cache)).RootElement.Clone() };
    }
    private sealed class FixtureClock : TimeProvider { public DateTimeOffset Now = new(2026, 12, 9, 0, 0, 0, TimeSpan.Zero); public override DateTimeOffset GetUtcNow() => Now; }
    private sealed class FixtureHttp(string valid, string invalid) : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++; return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Calls == 1 ? valid : invalid), Headers = { ETag = new System.Net.Http.Headers.EntityTagHeaderValue("\"synthetic-v1\"") } });
        }
    }

    private static async Task<JsonElement> DispatchFixture(NativeOperationRequest request, NativeOperationContext context, CancellationToken ct)
    {
        if (request.Kind == "permission") throw new UnauthorizedAccessException("Synthetic permission failure");
        if (request.Kind == "locked") throw new IOException("Synthetic lock failure", unchecked((int)0x80070020));
        if (request.Kind == "wait") await Task.Delay(Timeout.Infinite, ct);
        if (request.Kind is "start" or "start-cache") await context.StartSteamAsync(request.Kind == "start-cache", ct);
        return Element(request.Payload.GetProperty("fixture").GetBoolean());
    }
    private static async Task<object> Ipc(JsonElement a)
    {
        var kind = a.GetProperty("kind").GetString()!; var root = Path.Combine(Sandbox, kind, "NexaPlayOperations"); var starts = new List<bool>(); object? requestSnapshot = null;
        Process? Launch(ProcessStartInfo requested)
        {
            var path = requested.ArgumentList[1]; var request = PluginPaths.Read<NativeOperationRequest>(path);
            requestSnapshot = new { request.Kind, request.Payload, request.AwaitPayload, nonceValid = request.Nonce.Length == 32 && request.Nonce.All(Uri.IsHexDigit), pathBoundToNonce = Path.GetFileName(path) == request.Nonce + ".json" };
            var child = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true };
            if (Path.GetFileNameWithoutExtension(Environment.ProcessPath!).Equals("dotnet", StringComparison.OrdinalIgnoreCase)) child.ArgumentList.Add(typeof(Program).Assembly.Location);
            child.ArgumentList.Add("--ipc-child"); child.ArgumentList.Add(path); return Process.Start(child);
        }
        using var cancel = new CancellationTokenSource(); if (a.GetProperty("cancel").GetBoolean()) cancel.CancelAfter(750);
        bool? result = null; string? errorType = null; string? message = null;
        try { result = await NativeOperationProcess.RunAsync<bool>(kind, a.GetProperty("payload"), Sandbox, Sandbox, null, cancel.Token, root, Launch, (clear, ct) => { starts.Add(clear); return Task.CompletedTask; }); }
        catch (Exception e) { errorType = e.GetType().FullName; message = e.Message; }
        return new { request = requestSnapshot, result, errorType, message, steamStartRequests = starts, remainingJobFiles = Directory.Exists(Path.Combine(root, "jobs")) ? Directory.GetFiles(Path.Combine(root, "jobs")).Length : 0 };
    }
}
