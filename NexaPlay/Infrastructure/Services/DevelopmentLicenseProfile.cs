namespace NexaPlay.Infrastructure.Services;

public static class DevelopmentLicenseProfile
{
    public static bool IsStandard
    {
        get
        {
#if DEBUG
            return string.Equals(Environment.GetEnvironmentVariable("NEXAPLAY_LICENSE_PROFILE"), "standard", StringComparison.OrdinalIgnoreCase);
#else
            return false;
#endif
        }
    }

    public static string StoreDirectory(string appDataPath, bool standard) => standard
        ? Path.Combine(appDataPath, "development-licenses", "standard") : appDataPath;
}
