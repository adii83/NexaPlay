namespace NexaPlay.Core.Models;

public sealed record NexaPlayPluginStatus
{
    public bool Enabled { get; init; } = true;
    public bool SteamGames { get; init; } = true;
    public bool CloudFix { get; init; } = true;
    public bool Pending { get; init; }
    public bool RestartRequired { get; init; }
    public bool Busy { get; init; }
    public bool SetupAttempted { get; init; }
    public bool ElevationDeclined { get; init; }
    public int AttemptedRevision { get; init; }
    public int SetupRevision { get; init; }
    public string SteamPath { get; init; } = "";
    public string InstalledVersion { get; init; } = "";
    public string LatestVersion { get; init; } = "";
    public string Message { get; init; } = "Plugin belum disiapkan. Pilih Cek Kesehatan.";
    public string Defender { get; init; } = "Belum diperiksa";
    public DateTimeOffset? LastUpdateCheck { get; init; }
}
