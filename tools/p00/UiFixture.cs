// Compiled only into a private P00 snapshot by prepare_baseline.py.
// This file is never included in the shipping NexaPlay project.
using System.Reflection;
using System.Diagnostics;
using System.Text.Json;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using NexaPlay.Contracts.Services;
using NexaPlay.Core.Constants;
using NexaPlay.Core.Enums;
using NexaPlay.Core.Models;
using NexaPlay.Infrastructure.Services;
using NexaPlay.Presentation.Views.Pages;

namespace NexaPlay.Testing;

public class P00Proxy : DispatchProxy
{
    public Type Contract = typeof(object);
    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        if (method is null) throw new InvalidOperationException("Missing baseline method");
        if (method.Name.StartsWith("add_") || method.Name.StartsWith("remove_")) return null;
        if (new[] { "AddGameAsync", "RemoveGameAsync", "RestartSteamAsync", "RunAsync", "RunPreparedAsync", "ApplyAsync", "UnfixAsync", "AddExclusionAsync", "EnsurePathExcludedAsync", "LaunchInstallerAndExitAsync", "ActivateAsync", "DeactivateAsync", "ReportAsync", "ReportDetailsAsync" }.Contains(method.Name))
            throw new InvalidOperationException("P00 fixture does not execute mutations: " + method.Name);
        var type = method.ReturnType;
        if (type == typeof(Task)) return Task.CompletedTask;
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Task<>))
            return typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(type.GenericTypeArguments[0])
                .Invoke(null, new[] { Value(type.GenericTypeArguments[0], method.Name, args) });
        return Value(type, method.Name, args);
    }
    object? Value(Type type, string method, object?[]? args)
    {
        if (type == typeof(void)) return null;
        if (type == typeof(LicenseInfo)) return new LicenseInfo { Key = "SYNTHETIC-P00-NOT-A-LICENSE", DeviceId = "synthetic-device", Plan = Environment.GetEnvironmentVariable("P00_PLAN") == "Standard" ? LicensePlan.Standard : LicensePlan.Premium, Status = LicenseStatus.Valid };
        if (type == typeof(NexaPlayPluginStatus)) return new NexaPlayPluginStatus { SetupAttempted = true, Message = "Profil pengujian P00", InstalledVersion = "fixture", Enabled = false, SteamGames = false, CloudFix = false };
        if (type == typeof(AppUpdateCheckResult)) return new AppUpdateCheckResult { Message = "Fixture offline", LastCheckedAt = DateTimeOffset.UnixEpoch };
        if (type == typeof(CatalogUpdateResult)) return new CatalogUpdateResult(CatalogUpdateStatus.NoChange, 13, 13, 0, "fixture");
        if (type == typeof(DynamicFeedRefreshResult)) return new DynamicFeedRefreshResult(DynamicFeedChanges.None, 0, 0, 0, true);
        if (type == typeof(BypassTutorialVideo)) return new BypassTutorialVideo { Title = "Tutorial fixture P00", ThumbnailUrl = new Uri(P00Fixture.Poster).AbsoluteUri };
        if (type == typeof(GameDetailEntry)) return new GameDetailEntry { AppId = Convert.ToInt32(args![0]), ShortDescription = "Data sintetis untuk baseline migrasi P00.", AboutTheGame = "<p>Konten fixture lokal. Tidak mengakses akun atau layanan nyata.</p>", Developers = new[] { "Fixture Studio" }, Publishers = new[] { "Fixture Publisher" }, BackgroundImageUrl = P00Fixture.Poster, RawMetadataJson = JsonSerializer.Serialize(new { assets = new { library_capsule = new[] { new { url = P00Fixture.Poster } }, library_hero = new[] { new { url = P00Fixture.Poster } } } }) };
        if (type == typeof(string))
        {
            if (method == "GetDeviceId") return "synthetic-device";
            if (method == "GetLocalPath") return Path.Combine(AppConstants.AppDataPath, "runtime_catalog_sources", args![0]!.ToString() switch { "Popular" => "appid_populer.json", "NewFix" => "new_fix_games.json", "FixGames" => "fix_games.json", "SteamGames" => "steam_games.json", _ => "steam_sharing_website.json" });
            if (method == "GetCachedOrFetchAsync") return P00Fixture.Poster;
            if (method.Contains("Steam") || method.Contains("Lua")) return Path.Combine(P00Fixture.Root, "steam-fixture");
            return null;
        }
        if (type.IsGenericType)
        {
            var generic = type.GetGenericTypeDefinition();
            if (generic == typeof(IReadOnlyDictionary<,>)) return Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(type.GenericTypeArguments));
            if (generic == typeof(IReadOnlySet<>)) return Activator.CreateInstance(typeof(HashSet<>).MakeGenericType(type.GenericTypeArguments));
            if (generic == typeof(IReadOnlyList<>) || generic == typeof(IEnumerable<>))
            {
                if (method == "ListLibraryGames") return P00Fixture.Ids.Take(3).Select(id => id.ToString()).ToArray();
                return Array.CreateInstance(type.GenericTypeArguments[0], 0);
            }
        }
        if (type.IsValueType) return Activator.CreateInstance(type);
        return type.GetConstructor(Type.EmptyTypes) is not null ? Activator.CreateInstance(type) : null;
    }
}

public static class P00Fixture
{
    public static string Root => Environment.GetEnvironmentVariable("P00_ROOT") ?? throw new InvalidOperationException("P00_ROOT required");
    public static string Poster => Path.Combine(AppContext.BaseDirectory, "Assets", "Square150x150Logo.scale-200.png");
    public static int[] Ids => JsonSerializer.Deserialize<int[]>(File.ReadAllText(Path.Combine(Root, "ids.json")))!;
    static bool ReadyWritten;
    static bool Navigating;
    static string? LastCommand;

    public static void Configure(IServiceCollection services)
    {
        var dataPath = Path.GetFullPath(AppConstants.AppDataPath).Replace(@"\\?\", "");
        var rootPath = Path.GetFullPath(Root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!AppConstants.AppDataFolder.Equals("NexaPlayP00Baseline") || !dataPath.StartsWith(rootPath, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Baseline data isolation failed");
        var real = new[] { typeof(IAppLogService), typeof(IMetadataService), typeof(ICatalogBootstrapService), typeof(ICatalogRepository), typeof(ICatalogRefreshState), typeof(IBypassGamesDataService) };
        foreach (var contract in typeof(IMetadataService).Assembly.GetTypes().Where(t => t.IsInterface && t.Namespace == "NexaPlay.Contracts.Services" && !real.Contains(t)))
        {
            var proxy = (P00Proxy)DispatchProxy.Create(contract, typeof(P00Proxy));
            proxy.Contract = contract;
            services.AddSingleton(contract, proxy);
        }
        services.AddSingleton<INativeSharingPageService>(sp => new NativeSharingPageService(sp.GetRequiredService<ISteamGuardService>(), sp.GetRequiredService<IAccountReportService>(), sp.GetRequiredService<ISteamSharingWebsiteSource>(), Path.Combine(AppContext.BaseDirectory, "Assets", "Web", "steam-sharing"), (_, _, _) => Task.FromResult(Encoding.UTF8.GetBytes("<p>Panduan fixture P00.</p>"))));
    }

    public static void Ready(MainWindow window, int cards)
    {
        if (ReadyWritten) return;
        var requestedSize = Environment.GetEnvironmentVariable("P00_SIZE")?.Split('x');
        if (requestedSize is { Length: 2 })
            window.AppWindow.Resize(new Windows.Graphics.SizeInt32(int.Parse(requestedSize[0]), int.Parse(requestedSize[1])));
        int paints = 0;
        EventHandler<object>? handler = null;
        handler = async (_, _) =>
        {
            if (++paints < 2) return;
            CompositionTarget.Rendering -= handler;
            ReadyWritten = true;
            var now = DateTimeOffset.UtcNow;
            var start = Process.GetCurrentProcess().StartTime.ToUniversalTime();
            File.WriteAllText(Path.Combine(Root, "ready.json"), JsonSerializer.Serialize(new { started = start, ready = now, startupMs = (now.UtcDateTime - start).TotalMilliseconds, cards, appData = AppConstants.AppDataPath, profile = "offline-fixture-release", width = ((FrameworkElement)window.Content).ActualWidth, height = ((FrameworkElement)window.Content).ActualHeight, scale = ((FrameworkElement)window.Content).XamlRoot.RasterizationScale }));
            if (Environment.GetEnvironmentVariable("P00_CAPTURE") == "1") await Capture(window, "home");
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            timer.Tick += async (_, _) =>
            {
                var commandPath = Path.Combine(Root, "command.json");
                if (Navigating || !File.Exists(commandPath)) return;
                string command = File.ReadAllText(commandPath);
                if (command == LastCommand) return;
                LastCommand = command; Navigating = true;
                try
                {
                    var request = JsonSerializer.Deserialize<Dictionary<string, string>>(command)!;
                    var name = request["page"];
                    var frame = (Frame)((FrameworkElement)window.Content).FindName("ContentFrame");
                    var id = Ids[0];
                    if (name == "games") frame.Navigate(typeof(GamesPage));
                    if (name == "library") frame.Navigate(typeof(LibraryPage));
                    if (name == "bypass") frame.Navigate(typeof(BypassGamesPage), "all");
                    if (name == "sharing") frame.Navigate(typeof(BypassGamesPage), "steam-sharing-akun");
                    if (name == "detail") frame.Navigate(typeof(GameDetailPage), id);
                    if (name == "bypass-detail")
                    {
                        var fixes = await ((App)Application.Current).GetRequiredService<IBypassGamesDataService>().GetAllFixesAsync();
                        frame.Navigate(typeof(BypassGameDetailPage), (id, fixes.FirstOrDefault()));
                    }
                    if (name == "settings") frame.Navigate(typeof(SettingsPage));
                    await Task.Delay(1800);
                    await Capture(window, name);
                    File.WriteAllText(Path.Combine(Root, "capture-complete.json"), command);
                }
                catch (Exception ex) { File.WriteAllText(Path.Combine(Root, "capture-error.txt"), ex.ToString()); }
                finally { Navigating = false; }
            };
            timer.Start();
        };
        CompositionTarget.Rendering += handler;
    }
    static async Task Capture(MainWindow window, string name)
    {
        var bitmap = new RenderTargetBitmap();
        await bitmap.RenderAsync((FrameworkElement)window.Content);
        var pixels = await bitmap.GetPixelsAsync();
        using var reader = Windows.Storage.Streams.DataReader.FromBuffer(pixels);
        var bytes = new byte[pixels.Length]; reader.ReadBytes(bytes);
        var dir = Path.Combine(Root, "screenshots"); Directory.CreateDirectory(dir);
        await File.WriteAllBytesAsync(Path.Combine(dir, name + ".bgra"), bytes);
        File.WriteAllText(Path.Combine(dir, name + ".json"), JsonSerializer.Serialize(new { width = bitmap.PixelWidth, height = bitmap.PixelHeight, scale = ((FrameworkElement)window.Content).XamlRoot.RasterizationScale, note = "WinUI RenderTargetBitmap; embedded WebView content is not captured" }));
    }
}
