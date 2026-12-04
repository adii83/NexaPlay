using NexaPlay.Core.Models;
using NexaPlay.Infrastructure.Persistence;

internal static class AccountReportLimitChecks
{
    public static async Task RunAsync()
    {
        var folder = Path.Combine(Path.GetTempPath(), "nexaplay-report-limits-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var now = new DateTimeOffset(2026,12,3,1,0,0,TimeSpan.FromHours(7));
            var path = Path.Combine(folder,"limits.json");
            var store = new AccountReportLimitStore(path, () => now);
            int calls = 0;
            Task<AccountReportResult> Send(CancellationToken _) { calls++; return Task.FromResult(new AccountReportResult(true,"Sent","Fixture only")); }
            var parallel = await Task.WhenAll(Enumerable.Range(0,8).Select(_ => store.ExecuteAsync(" Fixture_User ",Send)));
            Check(parallel.Count(r => r.Success)==1 && calls==1, "Concurrent double clicks must send only one report per Steam account.");
            Check((await store.ExecuteAsync("fixture_user",Send)).RetryAfterSeconds==300, "Username casing/spacing and different cards must share the five-minute cooldown.");
            Check((await store.ExecuteAsync("another_user",Send)).Success, "Another Steam account must have an independent allowance.");
            now=now.AddMinutes(5);
            Check((await new AccountReportLimitStore(path,()=>now).ExecuteAsync("fixture_user",Send)).Success, "Cooldown must persist across restart and allow the exact five-minute boundary.");
            now=now.AddMinutes(5);
            Check((await store.ExecuteAsync("fixture_user",Send)).Success, "Third daily report must be allowed.");
            // Re-open to read the second process's persisted count before testing the daily limit.
            store=new AccountReportLimitStore(path,()=>now);
            now=now.AddMinutes(5);
            Check((await store.ExecuteAsync("fixture_user",Send)).RetryAfterSeconds is >300, "A fourth report must be blocked until the WIB day resets.");
            now=new DateTimeOffset(2026,12,4,0,0,0,TimeSpan.FromHours(7));
            Check((await store.ExecuteAsync("fixture_user",Send)).Success, "Daily quota must reset at midnight WIB.");
            var failed = new AccountReportLimitStore(Path.Combine(folder,"failure.json"),()=>now);
            Check(!(await failed.ExecuteAsync("fixture_user",_=>Task.FromResult(new AccountReportResult(false,"Fail","Fixture rejection")))).Success,
                "A definitive rejection must not report success.");
            Check((await failed.ExecuteAsync("fixture_user",Send)).Success, "A definitive failure must release its reservation.");
            var uncertain=new AccountReportLimitStore(Path.Combine(folder,"unknown.json"),()=>now);
            await uncertain.ExecuteAsync("fixture_user",_=>Task.FromResult(new AccountReportResult(false,"Unknown","Fixture timeout",DeliveryUncertain:true)));
            Check((await uncertain.ExecuteAsync("fixture_user",Send)).RetryAfterSeconds==300, "Unknown delivery must retain its reservation to prevent duplicate sends.");
            Check(!File.ReadAllText(path).Contains("fixture_user"), "Persisted quota must use a hash instead of the Steam login.");
            var broken=Path.Combine(folder,"broken.json");File.WriteAllText(broken,"invalid JSON");
            Check(!(await new AccountReportLimitStore(broken).ExecuteAsync("fixture_user",Send)).Success, "Corrupt quota history must not crash the application or send untracked reports.");
            Console.WriteLine("Account report quota self-check passed: per-account cooldown/day, concurrency, restart, WIB reset, failed/unknown delivery and private storage.");
        }
        finally { Directory.Delete(folder,true); }
    }
    private static void Check(bool value,string message) { if(!value)throw new InvalidOperationException(message); }
}
