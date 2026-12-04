using NexaPlay.Contracts.Services;
using NexaPlay.Core.Constants;
using NexaPlay.Core.Helpers;
using NexaPlay.Core.Models;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace NexaPlay.Infrastructure.Services;

/// <summary>The shared website UI reads this local adapter; JSON credentials never go to the VPS.</summary>
public sealed class NativeSharingPageService : INativeSharingPageService
{
    private readonly ISteamGuardService _guard;
    private readonly IAccountReportService _reports;
    private readonly ISteamSharingWebsiteSource _website;
    private readonly Func<int,string,CancellationToken,Task<byte[]>> _readGuide;
    public string AssetsRoot { get; }
    private static readonly HttpClient GuideClient=new(new HttpClientHandler{AllowAutoRedirect=false})
        {Timeout=TimeSpan.FromSeconds(8),MaxResponseContentBufferSize=256*1024};

    public NativeSharingPageService(ISteamGuardService guard,IAccountReportService reports,ISteamSharingWebsiteSource website)
        :this(guard,reports,website,Path.Combine(AppContext.BaseDirectory,"Assets","Web","steam-sharing"),ReadGuideAsync) { }

    internal NativeSharingPageService(ISteamGuardService guard,IAccountReportService reports,ISteamSharingWebsiteSource website,
        string assetsRoot,Func<int,string,CancellationToken,Task<byte[]>> readGuide)
    { _guard=guard;_reports=reports;_website=website;AssetsRoot=assetsRoot;_readGuide=readGuide; }

    private static NativeSharingResponse Json(int status,object body) => new(status,"application/json; charset=utf-8",JsonSerializer.SerializeToUtf8Bytes(body));
    private static NativeSharingResponse Error(int status,string message) => Json(status,new {api_version=1,error=message});

    public async Task<NativeSharingResponse> HandleAsync(FixEntry account,string requestUri,string method,string body,CancellationToken ct)
    {
        if(!Uri.TryCreate(requestUri,UriKind.Absolute,out var uri)||!SteamSharingNativeRules.IsOrigin(uri.GetLeftPart(UriPartial.Authority)))
            return Error(403,"Origin panel akun tidak sesuai.");
        var reference=SteamSharingNativeRules.Reference(account);
        var api=$"/api/app/v1/steam-sharing/{account.AppId}";
        if(method is "GET" or "HEAD")
        {
            var desktop=new[]{"desktop.css","desktop.js","account-ui.js","nexaplay-logo.png","font-inter-latin.woff2","font-space-grotesk-latin.woff2"};
            var fileName=Path.GetFileName(uri.AbsolutePath);
            string? relative=uri.AbsolutePath=="/app/v1/assets/"+fileName&&desktop.Contains(fileName)?"app/v1/assets/"+fileName:
                Regex.IsMatch(uri.AbsolutePath,"^/steam-sharing/assets/[a-zA-Z0-9_-]+\\.(png|jpg|jpeg|webp|svg)$")?"steam-sharing/assets/"+fileName:null;
            if(relative is not null)
            {
                var path=Path.Combine(AssetsRoot,relative);
                if(!File.Exists(path))return Error(404,"Aset panduan belum tersedia.");
                var type=Path.GetExtension(path) switch{".css"=>"text/css",".js"=>"text/javascript",".woff2"=>"font/woff2",".svg"=>"image/svg+xml",".jpg" or ".jpeg"=>"image/jpeg",".webp"=>"image/webp",_=>"image/png"};
                return new(200,type,method=="HEAD"?[]:await File.ReadAllBytesAsync(path,ct));
            }
        }
        if(uri.AbsolutePath==$"/app/v1/steam-sharing/{account.AppId}"&&method is "GET" or "HEAD")
        {
            if(!new[]{"full","accounts","guide"}.Any(panel=>SteamSharingWebsiteRules.IsAppUri(uri.AbsoluteUri,account.AppId,reference,panel)))
                return Error(404,"Referensi kartu akun tidak sesuai.");
            var html=await File.ReadAllBytesAsync(Path.Combine(AssetsRoot,"app","v1","assets","game.html"),ct);
            return new(200,"text/html; charset=utf-8",method=="HEAD"?[]:html);
        }
        if(method is "GET" or "HEAD")
        {
            if(uri.Query.Length!=0)return Error(400,"Pilihan akun tidak valid.");
            if(uri.AbsolutePath==api)
            {
                var available=!account.DapatkanKode||!string.IsNullOrEmpty(account.Username);
                return Json(200,new{api_version=1,appid=account.AppId,name=account.Title,default_access_id=reference.AccessId,
                    accesses=new[]{new{access_id=reference.AccessId,is_default=true,code_provider="legacy-email",
                        accounts=new[]{new{account_id=reference.AccountId,revision=1,platform="steam",platform_label="Steam",source="Utama",
                            username=account.Username??"",password=account.Password??"",code=new{available,required=account.DapatkanKode,methods=available?new[]{"email"}:[],reason=available?null:"code_unavailable"}}}}}});
            }
            var tail=uri.AbsolutePath.StartsWith(api+"/",StringComparison.Ordinal)?uri.AbsolutePath[(api.Length+1)..]:"";
            if(tail=="instructions"||tail=="help"||Regex.IsMatch(tail,"^help/[a-z0-9-]{1,80}$"))
            {
                var guideId=tail=="instructions"?await _website.ResolvePlayGuideAppIdAsync(account.AppId,ct):SteamSharingWebsiteSettings.DefaultDenuvoGuideAppId;
                return new(200,"application/json; charset=utf-8",await _readGuide(guideId,tail,ct));
            }
            return Error(404,"Endpoint akun tidak tersedia.");
        }
        var route=$"{api}/accesses/{reference.AccessId}/accounts/{reference.AccountId}/";
        if(method!="POST"||uri.Query.Length!=0||!uri.AbsolutePath.StartsWith(route,StringComparison.Ordinal))
            return Error(404,"Referensi akun tidak sesuai.");
        if(body.Length>8192)return Error(413,"Permintaan terlalu besar.");
        JsonDocument doc;
        try{doc=JsonDocument.Parse(body);}catch(JsonException){return Error(400,"Permintaan akun tidak valid.");}
        using(doc)
        {
            var value=doc.RootElement;
            if(value.ValueKind!=JsonValueKind.Object||!value.TryGetProperty("revision",out var revision)||revision.ValueKind!=JsonValueKind.Number||!revision.TryGetInt32(out var v)||v!=1)
                return Error(409,"Pilihan akun berubah. Buka ulang kartu akun.");
            if(uri.AbsolutePath==route+"code")
            {
                if(value.EnumerateObject().Any(p=>p.Name is not ("revision" or "method"))||
                    !value.TryGetProperty("method",out var selected)||selected.ValueKind!=JsonValueKind.String||selected.GetString()!="email")return Error(400,"Metode kode tidak tersedia.");
                ct.ThrowIfCancellationRequested();
                if (!account.DapatkanKode)
                    return Json(200,new{api_version=1,appid=account.AppId,access_id=reference.AccessId,account_id=reference.AccountId,revision=1,
                        status="not_required",message=SteamSharingNativeRules.NoGuardRequiredMessage});
                var result=await _guard.FetchLatestSteamGuardCodeAsync(account.Username??"",ct);
                if(result.StartsWith("Error:",StringComparison.Ordinal))return Error(503,result[6..].Trim());
                if(!Regex.IsMatch(result,"^[A-Z0-9]{5}$"))return Json(200,new{api_version=1,appid=account.AppId,access_id=reference.AccessId,
                    account_id=reference.AccountId,revision=1,pending=true,email=true,retry_after_seconds=10,message=SteamSharingNativeRules.NoEmailCodeMessage});
                return Json(200,new{api_version=1,appid=account.AppId,access_id=reference.AccessId,account_id=reference.AccountId,revision=1,
                    code=result,email=true,remaining=0,age_seconds=(int?)null});
            }
            if(uri.AbsolutePath==route+"report")
            {
                var reasons=new[]{"credentials_invalid","guard_code_failed","locked","banned","password_changed","slow_response","other"};
                if(value.EnumerateObject().Any(p=>p.Name is not("revision" or "reason" or "note"))||!value.TryGetProperty("reason",out var reason)||
                    reason.ValueKind!=JsonValueKind.String||!reasons.Contains(reason.GetString()))return Error(400,"Laporan akun tidak valid.");
                var note=value.TryGetProperty("note",out var noteValue)&&noteValue.ValueKind==JsonValueKind.String?noteValue.GetString()??"":"";
                if(note.Length>2000)return Error(400,"Catatan terlalu panjang.");
                var result=await _reports.ReportDetailsAsync(account,reason.GetString()!,note,ct);
                if (result.RetryAfterSeconds is { } retry)
                    return Json(429,new{api_version=1,error=result.Message,error_code="report_limit",retryable=true,retry_after_seconds=retry});
                return result.Success?Json(200,new{api_version=1,delivered=true,message=result.Message}):Error(409,result.Message);
            }
            return Error(404,"Aksi akun tidak tersedia.");
        }
    }

    private static async Task<byte[]> ReadGuideAsync(int appId,string tail,CancellationToken ct)
    {
        using var request=new HttpRequestMessage(HttpMethod.Get,$"{SteamSharingWebsiteSettings.Origin}/api/app/v1/steam-sharing/{appId}/{tail}");
        request.Headers.Authorization=new AuthenticationHeaderValue("Basic",Convert.ToBase64String(Encoding.UTF8.GetBytes(
            $"{SteamSharingWebsiteSettings.AccessUserName}:{SteamSharingWebsiteSettings.AccessPassword}")));
        using var response=await GuideClient.SendAsync(request,ct);response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsByteArrayAsync(ct);
    }
}
