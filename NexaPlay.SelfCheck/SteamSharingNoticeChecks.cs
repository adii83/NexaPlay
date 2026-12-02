using NexaPlay.Contracts.Services;
using NexaPlay.Core.Helpers;
using NexaPlay.Core.Models;
using NexaPlay.Infrastructure.Services;
using System.Text.Json;

internal static class SteamSharingNoticeChecks
{
    public static async Task RunAsync()
    {
        var root = Path.Combine(Path.GetTempPath(), "NexaPlay.SelfCheck", "sharing-notice-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var path = Path.Combine(root, "notice.json");
        var clock = new Clock(new DateTimeOffset(2026, 12, 2, 0, 0, 0, TimeSpan.Zero));
        var log = new FixtureLog();
        SteamSharingNoticeService NewService() => new(path, clock, log);
        var checks = 0;
        void Check(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); checks++; }
        try
        {
            var service = NewService();
            Check(await service.NeedsAcknowledgementAsync() && !service.IsVisitAccepted, "New visits require acknowledgement.");
            Check(!await service.AcknowledgeAsync(false, true) && !service.IsVisitAccepted && !File.Exists(path),
                "The two-day option alone must never acknowledge the rules or write a preference.");
            Check(await service.AcknowledgeAsync(true, false) && service.IsVisitAccepted && !File.Exists(path),
                "Read without suppression accepts only the current visit, even when no preference directory existed.");
            Check(!await service.NeedsAcknowledgementAsync(), "Subtabs and detail Back within an acknowledged visit must not repeat the notice.");
            service.EndVisit();
            Check(await service.NeedsAcknowledgementAsync(), "Re-entry without suppression must repeat the notice.");
            Check(await service.AcknowledgeAsync(true, true) && File.Exists(path), "Suppression must persist only on confirmed acknowledgement.");
            var bytes = await File.ReadAllTextAsync(path);
            var state = JsonSerializer.Deserialize<SteamSharingNoticeState>(bytes)!;
            var acceptedAt = clock.GetUtcNow();
            Check(state.Version == SteamSharingNoticeRules.CurrentVersion && state.SuppressedAtUtc == acceptedAt,
                "Persisted suppression must be anchored to confirmation time in UTC.");
            var restarted = NewService();
            Check(!await restarted.NeedsAcknowledgementAsync() && restarted.IsVisitAccepted, "Suppression must survive an application restart.");
            Check(await File.ReadAllTextAsync(path) == bytes, "Reading the preference must not extend its original expiry.");
            var departed = NewService();
            clock.BeforeRead = () => { clock.BeforeRead = null; departed.EndVisit(); };
            await departed.NeedsAcknowledgementAsync();
            Check(!departed.IsVisitAccepted, "A late suppression read must not re-acknowledge a visit after navigation has ended it.");
            clock.Now = acceptedAt.AddHours(48).AddTicks(-1);
            Check(!await NewService().NeedsAcknowledgementAsync(), "Suppression must still apply immediately before 48 hours.");
            clock.Now = acceptedAt.AddHours(48);
            Check(await NewService().NeedsAcknowledgementAsync(), "The next visit must require acknowledgement at exactly 48 hours.");
            Check(!await restarted.NeedsAcknowledgementAsync(), "Expiry must not interrupt an already acknowledged visit.");
            restarted.EndVisit();
            Check(await restarted.NeedsAcknowledgementAsync(), "Leaving and re-entering after expiry must show the notice again.");
            clock.Now = acceptedAt.AddHours(-1);
            Check(await NewService().NeedsAcknowledgementAsync(), "Rolling the system clock back must not extend suppression.");
            clock.Now = acceptedAt.AddHours(1);
            var invalidConfirmation = NewService();
            Check(!await invalidConfirmation.AcknowledgeAsync(false, false) && !invalidConfirmation.IsVisitAccepted &&
                await File.ReadAllTextAsync(path) == bytes, "Cancelled/unread confirmation must not alter an existing preference.");
            var noSuppression = NewService();
            Check(await noSuppression.AcknowledgeAsync(true, false) && !File.Exists(path), "An explicit non-suppressed acknowledgement clears prior suppression.");
            Check(await NewService().NeedsAcknowledgementAsync(), "The cleared choice must apply after restart.");
            await File.WriteAllTextAsync(path, "{broken-json");
            Check(await NewService().NeedsAcknowledgementAsync(), "Corrupt preference files must show the notice instead of crashing or bypassing it.");
            await File.WriteAllTextAsync(path, "null");
            Check(await NewService().NeedsAcknowledgementAsync(), "Null persisted state must require acknowledgement.");
            await File.WriteAllTextAsync(path, JsonSerializer.Serialize(new SteamSharingNoticeState(999, clock.Now)));
            Check(await NewService().NeedsAcknowledgementAsync(), "Changed rules versions must require acknowledgement.");
            await File.WriteAllTextAsync(path, JsonSerializer.Serialize(new SteamSharingNoticeState(SteamSharingNoticeRules.CurrentVersion, null)));
            Check(await NewService().NeedsAcknowledgementAsync(), "Missing suppression timestamps must require acknowledgement.");
            Check(!SteamSharingNoticeRules.ShouldShow(new(SteamSharingNoticeRules.CurrentVersion, acceptedAt.ToOffset(TimeSpan.FromHours(7))),
                acceptedAt.AddHours(1)), "Timezone offsets must represent the same confirmation instant.");
            using var cancelled = new CancellationTokenSource();
            cancelled.Cancel();
            var untouched = NewService();
            var cancelledAsExpected = false;
            try { await untouched.AcknowledgeAsync(true, true, cancelled.Token); }
            catch (OperationCanceledException) { cancelledAsExpected = true; }
            Check(cancelledAsExpected && !untouched.IsVisitAccepted, "Cancelled navigation must not create an accepted visit.");
            var blocker = Path.Combine(root, "file-instead-of-directory");
            await File.WriteAllTextAsync(blocker, "fixture");
            var unwritable = new SteamSharingNoticeService(Path.Combine(blocker, "notice.json"), clock, log);
            Check(!await unwritable.AcknowledgeAsync(true, true) && unwritable.IsVisitAccepted,
                "Save failure must preserve actual read consent for this visit and report that persistence failed.");
            unwritable.EndVisit();
            Check(await unwritable.NeedsAcknowledgementAsync(), "Save failure must not silently suppress future visits.");
            Check(!Directory.EnumerateFiles(root, "*.tmp").Any(), "Atomic preference writes must clean up their temporary files.");
        }
        finally { Directory.Delete(root, recursive: true); }
        Console.WriteLine($"Steam Sharing notice self-check passed: {checks} checks for mandatory consent, visits, restart, exact 48-hour expiry, clock/version changes, cancellation and storage failures.");
    }

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public Action? BeforeRead { get; set; }
        public override DateTimeOffset GetUtcNow() { BeforeRead?.Invoke(); return Now; }
    }

    private sealed class FixtureLog : IAppLogService
    {
        public event EventHandler<string>? LogAppended;
        public void Log(string message) => LogAppended?.Invoke(this, message);
        public void Log(string category, string message) => Log(message);
        public IReadOnlyList<string> GetRecentLogs(int count = 200) => [];
        public Task<string> GetFullLogAsync() => Task.FromResult("");
        public void Clear() { }
    }
}
