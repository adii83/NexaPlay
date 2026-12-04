using NexaPlay.Core.Enums;
using NexaPlay.Core.Helpers;
using NexaPlay.Infrastructure.Services;

internal static class BypassDenuvoTabChecks
{
    private static int _checks;
    private static void Check(bool value, string message) { _checks++; if (!value) throw new Exception("Denuvo tab: " + message); }
    internal static async Task RunAsync()
    {
        const string json = """
        {"games":[
          {"appid":42,"target_appid":1938090,"title":"Explicit Denuvo","category":"denuvo","premium":true,"password":"fixture","exe_hint":"game.exe","use_shortcut":true,"files":[{"part":1,"filename":"fix.zip","gdrive_url":"https://fixture.test/fix.zip"}]},
          {"appid":43,"title":"Ubisoft Denuvo plus launcher","category":"ubisoft","protection":true},
          {"appid":44,"title":"Local Denuvo","category":"other","protection":true},
          {"appid":45,"title":"Regular","category":"other"},
          {"appid":46,"title":"Unknown category","category":"future"},
          {"appid":47,"title":"Steam account","category":"steam-sharing","protection":true},
          {"appid":1693980,"title":"Dead Space","category":"ea","premium":true}
        ]}
        """;
        var original = BypassGamesDataService.ParseFixGamesJson(json);
        Check(original.Count == 7, "feed entries lost");
        Check(original.Single(e => e.AppId == 42).Category == GameCategory.Denuvo, "category denuvo not recognized");
        Check((int)GameCategory.SteamSharing == 7 && (int)GameCategory.SteamAccount == 6, "existing enum identities changed");
        var overrides = new Dictionary<int, GameCategory> { [44] = GameCategory.Denuvo, [47] = GameCategory.Denuvo };
        var preview = BypassGamesDataService.ParseFixGamesJson(json, overrides);
        Check(preview.Single(e => e.AppId == 44).Category == GameCategory.Denuvo, "local override ignored");
        Check(preview.Single(e => e.AppId == 43).Category == GameCategory.Ubisoft, "unselected third party entry moved");
        Check(preview.Single(e => e.AppId == 47).Category == GameCategory.SteamSharing, "Steam Sharing page type changed");
        Check(BypassGamesDataService.ParseFixGamesJson(json).Single(e => e.AppId == 44).Category == GameCategory.Other, "preview mutated source/shared parser");
        var entry = preview.Single(e => e.AppId == 42);
        Check(entry.TargetAppId == 1938090 && entry.UseShortcut && entry.ExeHint == "game.exe" && entry.Password == "fixture" && entry.Files.Single().Filename == "fix.zip", "category classification changed execution data");
        var index = new BypassListingIndex(preview, preview.Where(e => e.IsSteamType).ToArray());
        Check(index.GetPage("denuvo", "", true, true, 1, 60).Items.Select(e => e.AppId).Order().SequenceEqual(new[] { 42, 44 }), "Denuvo tab mixed with Other");
        Check(index.GetPage("other", "", true, true, 1, 60).Items.Select(e => e.AppId).Order().SequenceEqual(new[] { 45, 46 }), "Other includes moved games");
        Check(index.GetPage("all", "", true, true, 1, 60).TotalCount == 6, "All duplicates/lost non-Steam entries");
        Check(index.GetPage("denuvo", "Explicit", true, true, 1, 60).Items.Single().AppId == 42, "Denuvo search failed");
        Check(index.GetPage("denuvo", "", true, false, 1, 60).Items.Single().AppId == 44, "Standard filter failed");
        Check(index.GetPage("denuvo", "", false, true, 1, 60).Items.Single().AppId == 42, "Premium filter failed");
        Check(index.GetPage(SteamSharingCategories.BypassId, "", true, true, 1, 60).Items.Single().AppId == 47, "Steam Sharing Denuvo mixed with new Bypass tab");
        var root = Path.Combine(Path.GetTempPath(), "nexaplay-denuvo-tab-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var source = Path.Combine(root, "fix_games.json"); var recent = Path.Combine(root, "new_fix_games.json");
            File.WriteAllText(source, json); File.WriteAllText(recent, json);
            var service = new BypassGamesDataService(new NullLogService(), new SqliteCatalogRepository(null!), root);
            var main = (await service.GetAllFixesAsync()).Single(e => e.AppId == 1693980);
            var home = (await service.GetNewFixesAsync()).Single(e => e.AppId == 1693980);
#if NEXAPLAY_DENUVO_PREVIEW
            Check(main.Category == GameCategory.Denuvo && home.Category == GameCategory.Denuvo, "opt-in resource not applied consistently to feed/Home");
#else
            Check(main.Category == GameCategory.EA && home.Category == GameCategory.EA, "normal build applied a preview override");
#endif
            Check(File.ReadAllText(source) == json && File.ReadAllText(recent) == json, "feed files were rewritten");
        }
        finally
        {
            if (Path.GetDirectoryName(Path.GetFullPath(root)) != Path.GetTempPath().TrimEnd('\\') || !Path.GetFileName(root).StartsWith("nexaplay-denuvo-tab-")) throw new IOException("Unsafe fixture cleanup");
            Directory.Delete(root, true);
        }
        Console.WriteLine($"Bypass Denuvo tab passed: {_checks} assertions; parser, filters, source preservation and preview isolation.");
    }
}
