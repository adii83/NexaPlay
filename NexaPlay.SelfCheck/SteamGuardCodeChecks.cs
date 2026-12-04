using NexaPlay.Contracts.Services;
using NexaPlay.Infrastructure.Services;

internal static class SteamGuardCodeChecks
{
    public static async Task RunAsync()
    {
        var log = new GuardLog();
        const string notice = "Belum ada kode yang masuk. Minta kode saat login Steam, lalu coba lagi.";
        Check(SteamGuardService.ReadCodeForAccount("Hi fixture_user, your code is A1B2C", "fixture_user") == "A1B2C",
            "An email for the selected account must preserve its valid code.");
        Check(SteamGuardService.ReadCodeForAccount("STEAM: Dear USER1, code A1B2C", "USER1") == "A1B2C",
            "Steam branding and a five-character login must not be mistaken for the code.");
        foreach (var body in new[] { "Hi another_user, code A1B2C", "Hi fixture_user_extra, code A1B2C", "Hi fixture_user, welcome back" })
            Check(SteamGuardService.ReadCodeForAccount(body, "fixture_user") == notice,
                "Missing code, another account and substring username matches must use the exact no-email message.");
        bool worker = false;
        SynchronizationContext? backendContext = null;
        var service = new SteamGuardService(log, (user, token) =>
        {
            worker = Thread.CurrentThread.IsThreadPoolThread;
            backendContext = SynchronizationContext.Current;
            return Task.FromResult("FIXTURE");
        }, TimeSpan.FromSeconds(2));
        var previous = SynchronizationContext.Current;
        Task<string> request;
        try
        {
            SynchronizationContext.SetSynchronizationContext(new SynchronizationContext());
            request = service.FetchLatestSteamGuardCodeAsync("fixture-user");
        }
        finally { SynchronizationContext.SetSynchronizationContext(previous); }
        Check(await request == "FIXTURE" && worker && backendContext is null,
            "Transport setup must run outside the caller's UI synchronization context.");

        // A transport ignoring cancellation must still return a bounded result.
        var late = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var timed = new SteamGuardService(log, (_, _) => late.Task, TimeSpan.FromMilliseconds(50));
        var timeout = await timed.FetchLatestSteamGuardCodeAsync("fixture-user").WaitAsync(TimeSpan.FromSeconds(3));
        Check(timeout.StartsWith("Error:") && timeout.Contains("30 detik"), "A stalled transport must yield a clear timeout result.");
        late.SetResult("LATE_FIXTURE");

        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cleanup = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken transportToken = default;
        var cancellable = new SteamGuardService(log, (_, token) =>
        {
            transportToken = token;
            entered.SetResult();
            return cleanup.Task;
        }, TimeSpan.FromSeconds(10));
        using var cancel = new CancellationTokenSource();
        var pending = cancellable.FetchLatestSteamGuardCodeAsync("fixture-user", cancel.Token);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(3));
        cancel.Cancel();
        var cancelled = false;
        try { await pending.WaitAsync(TimeSpan.FromSeconds(3)); }
        catch (OperationCanceledException) { cancelled = true; }
        Check(cancelled && transportToken.IsCancellationRequested, "Leaving detail must cancel the transport and propagate cancellation, not show a timeout/code.");
        cleanup.SetResult("LATE_FIXTURE");
        Check(log.Messages.All(m => !m.Contains("FIXTURE") && !m.Contains("fixture-user")), "Diagnostic logs must omit account identifiers and code contents.");
        Console.WriteLine("Steam Guard self-check passed: off-dispatcher transport, deadline even when cancellation is ignored, caller cancellation, and redacted logging.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class GuardLog : IAppLogService
    {
        public List<string> Messages { get; } = [];
        public event EventHandler<string>? LogAppended { add { } remove { } }
        public void Log(string message) { lock (Messages) Messages.Add(message); }
        public void Log(string category, string message) => Log(message);
        public IReadOnlyList<string> GetRecentLogs(int count = 200) => Messages;
        public Task<string> GetFullLogAsync() => Task.FromResult(string.Join('\n', Messages));
        public void Clear() => Messages.Clear();
    }
}
