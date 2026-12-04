using NexaPlay.Core.Enums;

namespace NexaPlay.Core.Models;

/// <summary>A single downloadable part of a fix archive</summary>
public sealed class FixFile
{
    public int Part { get; init; }
    public string Filename { get; init; } = string.Empty;
    public string GDriveId { get; init; } = string.Empty;
    public string GDriveUrl { get; init; } = string.Empty;
}

/// <summary>A fix entry from fix_games.json or steam_games.json</summary>
public sealed class FixEntry
{
    public int AppId { get; init; }
    /// <summary>Optional installed-game ID; AppId remains the catalogue/package identity.</summary>
    public int? TargetAppId { get; init; }
    public int EffectiveTargetAppId => TargetAppId ?? AppId;
    public string Title { get; init; } = string.Empty;
    public string Publisher { get; init; } = string.Empty;
    public GameCategory Category { get; init; }
    public string? PosterUrl { get; init; }
    public string? Username { get; init; }
    public string? Password { get; init; }
    public bool IsPremium { get; init; }
    public bool HasDenuvo { get; init; }
    public bool RequiresThirdParty { get; init; }
    /// <summary>Optional protection value explicitly supplied by the account feed.</summary>
    public bool? ProtectionOverride { get; init; }
    public bool UsesSteamSharingWebsite { get; init; }
    public SteamSharingAppAccess? SharingAppAccess { get; init; }
    public string AccountLabel { get; set; } = string.Empty;
    public bool HasAccountLabel => !string.IsNullOrEmpty(AccountLabel);
    public bool AktivasiOffline { get; init; }
    public bool DapatkanKode { get; init; }

    // Computed helpers
    public bool HasPopularCover => !string.IsNullOrWhiteSpace(PosterUrl) && PosterUrl != "NO CONTENT";
    public bool IsAppIdOnly => !HasPopularCover && (string.IsNullOrWhiteSpace(Title) ||
        string.Equals(Title.Trim(), $"App {AppId}", StringComparison.OrdinalIgnoreCase) || Title.Trim() == AppId.ToString() ||
        SharingAppAccess is not null && Title.StartsWith($"App {AppId} · ", StringComparison.OrdinalIgnoreCase));
    public bool IsSteamType => Category == GameCategory.SteamAccount || Category == GameCategory.SteamSharing;
    public bool ShowAktivasiOfflineBadge => AktivasiOffline;
    public bool ShowSteamSharingBadge => Category == GameCategory.SteamSharing;

    public string? ExeHint { get; init; }
    public string? LaunchOption { get; init; }
    public bool UseShortcut { get; init; }
    public IReadOnlyList<FixFile> Files { get; init; } = Array.Empty<FixFile>();
    public string InstallHint => $"Usually installed at: steamapps/common/{Title}";

    public FixEntry CopyForListing(string? posterUrl, bool isPremium) => new()
    {
        AppId = AppId,
        TargetAppId = TargetAppId,
        Title = Title,
        Publisher = Publisher,
        Category = Category,
        PosterUrl = posterUrl,
        Username = Username,
        Password = Password,
        IsPremium = isPremium,
        HasDenuvo = HasDenuvo,
        RequiresThirdParty = RequiresThirdParty,
        ProtectionOverride = ProtectionOverride,
        UsesSteamSharingWebsite = UsesSteamSharingWebsite,
        SharingAppAccess = SharingAppAccess,
        AccountLabel = AccountLabel,
        AktivasiOffline = AktivasiOffline,
        DapatkanKode = DapatkanKode,
        ExeHint = ExeHint,
        LaunchOption = LaunchOption,
        UseShortcut = UseShortcut,
        Files = Files
    };
}
