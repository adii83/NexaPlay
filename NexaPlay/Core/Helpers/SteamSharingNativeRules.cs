using NexaPlay.Core.Models;
using System.Security.Cryptography;
using System.Text;

namespace NexaPlay.Core.Helpers;

public static class SteamSharingNativeRules
{
    public const string Origin = "https://sharing.nexaplay.local";
    public const string Host = "sharing.nexaplay.local";
    public const string NoGuardRequiredMessage = "Tidak Diperlukan Kode Steam Guard Untuk Mengakses Akun Ini.";
    public const string NoEmailCodeMessage = "Belum ada kode yang masuk. Minta kode saat login Steam, lalu coba lagi.";

    public static bool IsOrigin(string? value) => Uri.TryCreate(value,UriKind.Absolute,out var uri) &&
        uri.Scheme==Uri.UriSchemeHttps && uri.IdnHost==Host && uri.IsDefaultPort &&
        uri.UserInfo.Length==0 && uri.AbsolutePath=="/" && uri.Query.Length==0 && uri.Fragment.Length==0;

    public static SteamSharingAppAccess Reference(FixEntry entry)
    {
        if (!entry.IsSteamType || entry.UsesSteamSharingWebsite || entry.AppId<=0)
            throw new ArgumentException("Native account reference required.");
        var key=$"{entry.AppId}:{entry.Username?.Trim().ToLowerInvariant()}";
        static string Id(string value) => new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(value)).AsSpan(0,16)).ToString("D");
        return new(Origin,Id("access:"+key),Id("account:"+key));
    }
}
