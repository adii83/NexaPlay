// Test-path configuration only. Never compile the production AppConstants into this harness:
// CatalogBootstrapService also deletes a legacy cache through AppConstants.AppDataPath.
namespace NexaPlay.Core.Constants;
internal static class AppConstants
{
    public static string AppDataPath { get; set; } = Path.Combine(Path.GetTempPath(), "nexaplay-p00-unconfigured");
    public const string CatalogSeedRelativePath = "data/catalog/catalog_seed.sqlite";
    public static string CatalogDatabasePath => Path.Combine(AppDataPath, "catalog.sqlite");
    public const string LegacyGamesFilterCacheFileName = "games_filter_index_cache_v3.json";
    public const string AccountReportLimitFileName = "fixture-limits.json";
    public const string OnlineFixCatalogUrl = "https://example.invalid/fixture?source=synthetic";
    public static string LocalAppDataPath => AppDataPath;
}
