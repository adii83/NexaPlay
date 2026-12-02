namespace NexaPlay.Core.Constants;

public static class SteamSharingWebsiteSettings
{
    public const string Origin = "https://sharing.nexaplayid.store";
    public const string AppIdsFileName = "appid_steam_sharing.json";
    public const int DefaultDenuvoGuideAppId = 2161700;
    public const string SeedFileName = "steam_web_appids.json";
    public const string AppIdsUrl = "https://raw.githubusercontent.com/adii83/Nexaplay-Metadata-Override/main/steam_games/appid_steam_sharing.json";
    // Sent only in an HTTP authentication response for the configured HTTPS origin.
    public const string AccessUserName = "nexaplayid";
    public const string AccessPassword = "nexaplayid.store83geel";
}
