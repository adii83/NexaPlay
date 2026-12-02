using NexaPlay.Contracts.Services;
using NexaPlay.Core.Enums;
using NexaPlay.Core.Helpers;
using NexaPlay.Core.Models;
using NexaPlay.Infrastructure.Services;
using System.Text.Json;
using System.Text;
using System.Security.Cryptography;

internal static class SharedAccountPageChecks
{
    public static async Task RunAsync()
    {
        var assets=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../NexaPlay/Assets/Web/steam-sharing"));
        var guard=new Guard();var reports=new Reports();var website=new Website();var reads=0;
        var service=new NativeSharingPageService(guard,reports,website,assets,(id,tail,ct)=>
        {reads++;return Task.FromResult(Encoding.UTF8.GetBytes("{\"api_version\":1,\"html\":\"<p>Fixture</p>\"}"));});
        var entry=new FixEntry{AppId=101,Title="Fixture account",Category=GameCategory.SteamSharing,Username="fixture-user",Password="fixture",DapatkanKode=true};
        var reference=SteamSharingNativeRules.Reference(entry);
        var url=SteamSharingWebsiteRules.GetAppUri(101,reference,"accounts");
        var api=SteamSharingNativeRules.Origin+"/api/app/v1/steam-sharing/101";
        var code=$"{api}/accesses/{reference.AccessId}/accounts/{reference.AccountId}/code";
        Check((await service.HandleAsync(entry,url.AbsoluteUri,"GET","",default)).Status==200,"Native panel must load the same packaged HTML.");
        var snapshot=await service.HandleAsync(entry,api,"GET","",default);
        Check(snapshot.Status==200&&reads==0&&guard.Calls==0,"Local snapshot must not contact a code provider or the VPS.");
        Check(Encoding.UTF8.GetString(snapshot.Body).Contains("fixture-user"),"Local snapshot must contain only this card's credentials.");
        Check((await service.HandleAsync(entry,code,"POST","{\"revision\":1,\"method\":\"email\"}",default)).Status==200&&guard.Calls==1&&guard.Username==entry.Username,
            "Email lookup must use the bound JSON card, never a username supplied by HTML.");
        foreach(var body in new[]{"{\"revision\":1,\"method\":\"totp\"}","{\"revision\":2,\"method\":\"email\"}","{\"revision\":1,\"method\":\"email\",\"username\":\"other\"}"})
            Check((await service.HandleAsync(entry,code,"POST",body,default)).Status>=400,"Invalid methods/revisions/identities must be rejected.");
        Check(guard.Calls==1,"Rejected requests must not reach IMAP.");
        Check((await service.HandleAsync(entry,code.Replace(reference.AccountId!,Guid.NewGuid().ToString()),"POST","{\"revision\":1,\"method\":\"email\"}",default)).Status==404,"Another account ID must not reach this card.");
        Check((await service.HandleAsync(entry,api.Replace("sharing.nexaplay.local","sharing.nexaplay.local.evil.test"),"GET","",default)).Status==403,"Virtual origin spoofing must be rejected.");
        var report=await service.HandleAsync(entry,code[..^4]+"report","POST","{\"revision\":1,\"reason\":\"locked\",\"note\":\"fixture note\"}",default);
        Check(report.Status==200&&ReferenceEquals(entry,reports.Entry)&&reports.Reason=="locked"&&reports.Note=="fixture note","Reports must preserve the native backend and submitted details.");
        await service.HandleAsync(entry,api+"/instructions","GET","",default);
        Check(reads==1,"Only guides may use the read-only website reader.");
        var noGuard = new FixEntry { AppId=102, Title="No guard fixture", Category=GameCategory.SteamAccount,
            Username="fixture-no-guard", Password="fixture", DapatkanKode=false };
        var noGuardReference=SteamSharingNativeRules.Reference(noGuard);
        var noGuardApi=SteamSharingNativeRules.Origin+"/api/app/v1/steam-sharing/102";
        var noGuardCode=$"{noGuardApi}/accesses/{noGuardReference.AccessId}/accounts/{noGuardReference.AccountId}/code";
        using(var noGuardSnapshot=JsonDocument.Parse((await service.HandleAsync(noGuard,noGuardApi,"GET","",default)).Body))
        {
            var capability=noGuardSnapshot.RootElement.GetProperty("accesses")[0].GetProperty("accounts")[0].GetProperty("code");
            Check(capability.GetProperty("available").GetBoolean()&&!capability.GetProperty("required").GetBoolean(),
                "No-guard JSON accounts must expose the normal code UI with an explicit not-required capability.");
        }
        for(var attempt=0;attempt<2;attempt++)
        {
            var response=await service.HandleAsync(noGuard,noGuardCode,"POST","{\"revision\":1,\"method\":\"email\"}",default);
            using var result=JsonDocument.Parse(response.Body);
            Check(response.Status==200&&result.RootElement.GetProperty("status").GetString()=="not_required"&&
                result.RootElement.GetProperty("message").GetString()==SteamSharingNativeRules.NoGuardRequiredMessage&&
                !result.RootElement.TryGetProperty("code",out _)&&!result.RootElement.TryGetProperty("pending",out _),
                "No-guard requests must return the exact informational message, not a fake code or polling state.");
        }
        foreach(var body in new[]{"{\"revision\":1,\"method\":\"totp\"}","{\"revision\":2,\"method\":\"email\"}","{\"revision\":1,\"method\":\"email\",\"username\":\"other\"}"})
            Check((await service.HandleAsync(noGuard,noGuardCode,"POST",body,default)).Status>=400,
                "No-guard handling must retain method/revision/identity validation.");
        Check((await service.HandleAsync(noGuard,noGuardCode.Replace(noGuardReference.AccountId!,Guid.NewGuid().ToString()),"POST","{\"revision\":1,\"method\":\"email\"}",default)).Status==404,
            "No-guard handling must remain pinned to its own account.");
        var missingUsername=new FixEntry {AppId=103,Category=GameCategory.SteamAccount,DapatkanKode=true};
        using(var requiredSnapshot=JsonDocument.Parse((await service.HandleAsync(missingUsername,SteamSharingNativeRules.Origin+"/api/app/v1/steam-sharing/103","GET","",default)).Body))
        {
            var capability=requiredSnapshot.RootElement.GetProperty("accesses")[0].GetProperty("accounts")[0].GetProperty("code");
            Check(!capability.GetProperty("available").GetBoolean()&&capability.GetProperty("required").GetBoolean(),
                "Missing required-code credentials must not be misclassified as no Steam Guard.");
        }
        Check(guard.Calls==1&&reads==1,"No-guard requests must never reach email transport or the VPS guide reader.");
        using var manifest=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(assets,"asset-manifest.json")));
        foreach(var row in manifest.RootElement.EnumerateArray())
            Check(Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(Path.Combine(assets,row.GetProperty("file").GetString()!)))).Equals(row.GetProperty("sha256").GetString(),StringComparison.OrdinalIgnoreCase),"Packaged UI must match the synced shared renderer.");
        const string a="11111111-1111-4111-8111-111111111111",b="22222222-2222-4222-8222-222222222222";
        var cards=SteamSharingWebsiteSource.ParseCards($$"""{"api_version":1,"cards":[{"appid":101,"access_id":"{{a}}","account_id":"{{b}}"},{"appid":101,"access_id":"{{b}}","account_id":"{{a}}"}]}""");
        Check(cards.Count==2,"Two references for one App ID must remain separate cards.");
        var pinned=new SteamSharingAppAccess("https://sharing.nexaplayid.store",a,b);
        var pinnedUrl=SteamSharingWebsiteRules.GetAppUri(101,pinned,"accounts");
        Check(!SteamSharingWebsiteRules.IsAppUri(pinnedUrl.AbsoluteUri.Replace(a,b),101,pinned,"accounts",true),"Pinned cards cannot navigate to another access through the former selector allowance.");
        Console.WriteLine("Shared account page checks passed: exact assets, native snapshot/provider isolation, no-guard results without provider calls, pinned identities, reports, and separate per-account references.");
    }
    private static void Check(bool value,string message){if(!value)throw new InvalidOperationException(message);}
    private sealed class Guard:ISteamGuardService
    {public int Calls;public string? Username;public Task<string> FetchLatestSteamGuardCodeAsync(string username,CancellationToken cancellationToken=default){Calls++;Username=username;return Task.FromResult("FIX42");}}
    private sealed class Reports:IAccountReportService
    {
        public FixEntry? Entry;public string? Reason,Note;
        public Task<AccountReportResult> ReportAsync(FixEntry entry,CancellationToken ct=default)=>throw new InvalidOperationException("Details required.");
        public Task<AccountReportResult> ReportDetailsAsync(FixEntry entry,string reason,string note,CancellationToken ct=default)
        {Entry=entry;Reason=reason;Note=note;return Task.FromResult(new AccountReportResult(true,"Fixture","Saved"));}
    }
    private sealed class Website:ISteamSharingWebsiteSource
    {public Task<IReadOnlyList<FixEntry>> GetGamesAsync(CancellationToken ct=default)=>Task.FromResult<IReadOnlyList<FixEntry>>([]);public Task<int> ResolvePlayGuideAppIdAsync(int id,CancellationToken ct=default)=>Task.FromResult(2161700);}
}
