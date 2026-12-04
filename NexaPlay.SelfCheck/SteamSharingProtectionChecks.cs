using Microsoft.Data.Sqlite;
using NexaPlay.Contracts.Services;
using NexaPlay.Core.Enums;
using NexaPlay.Core.Helpers;
using NexaPlay.Core.Models;
using NexaPlay.Infrastructure.Services;

internal static class SteamSharingProtectionChecks
{
    public static async Task RunAsync()
    {
        CheckPagination();
        using var illustrated = System.Text.Json.JsonDocument.Parse("""{"html":"<p>Panduan</p><img src='/image.png'>"}""");
        using var empty = System.Text.Json.JsonDocument.Parse("""{"html":" "}""");
        Check(SteamSharingWebsiteSource.HasPlayGuide(illustrated.RootElement) &&
            !SteamSharingWebsiteSource.HasPlayGuide(empty.RootElement), "Missing guides must use the Denuvo fallback, while illustrated guides keep their own App ID.");
        // Duplicate App IDs, both legacy page types, and protection overrides are independent.
        const string json = """
        [
          {"appid":10,"title":"Catalog Denuvo","poster":"a.jpg","username":"fixture-a","password":"fixture","premium":true},
          {"appid":10,"title":"Explicit Account","poster":"b.jpg","username":"fixture-b","password":"fixture","category":"steam-sharing","protection":false,"aktivasi_offline":true},
          {"appid":20,"title":"Legacy Account Denuvo","poster":"c.jpg","username":"fixture","password":"fixture","category":"steam-sharing"},
          {"appid":30,"title":"Effective Overlay Denuvo","poster":"d.jpg","username":"fixture","password":"fixture"},
          {"appid":40,"title":"Unknown","poster":"e.jpg","username":"fixture","password":"fixture"},
          {"appid":50,"title":"Override Denuvo","poster":"f.jpg","username":"fixture","password":"fixture"},
          {"appid":60,"title":"Override Account","poster":"g.jpg","username":"fixture","password":"fixture"},
          {"appid":70,"title":"Explicit Denuvo","poster":"h.jpg","username":"fixture","password":"fixture","protection":true},
          {"appid":80,"title":"Explicit Non-Denuvo","poster":"i.jpg","username":"fixture","password":"fixture","protection":false},
          {"appid":90,"title":"Malformed Protection","poster":"j.jpg","username":"fixture","password":"fixture","protection":"true"},
          {"appid":95,"title":"Null Protection","poster":"k.jpg","username":"fixture","password":"fixture","protection":null}
        ]
        """;
        var tempBase = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "NexaPlay.SelfCheck"));
        var root = Path.Combine(tempBase, "steam-sharing-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var database = Path.Combine(root, "catalog.sqlite");
            await CreateCatalogAsync(database);
            var bootstrap = new FixtureBootstrap(database);
            await new CatalogBootstrapService(new NullLogService(), database, database).EnsureReadyAsync();
            var repository = new SqliteCatalogRepository(bootstrap);
            var runtime = new Dictionary<int, CatalogRuntimeOverride>
            {
                [30] = new(Protection: true), [50] = new(Protection: true), [60] = new(Protection: false),
                [70] = new(Protection: false), [80] = new(Protection: true)
            };
            await repository.ReplaceRuntimeOverridesAsync(runtime);
            Check((await repository.GetByAppIdAsync(30))?.HasDenuvo == true, "Fixture must reproduce effective feed-membership protection.");
            var finalFlags = await repository.GetEffectiveProtectionByAppIdsAsync([10, 10, 30, 40]);
            var index = await repository.GetListingIndexByAppIdsAsync(Enumerable.Range(1, 1700).ToArray());
            Check(index.Count == 7 && index[30].HasDenuvo && !index[60].HasDenuvo && index[10].Title == "a",
                "Lightweight index must preserve final protection/title across SQLite chunks.");
            Check(finalFlags.Count == 2 && finalFlags[10] && finalFlags[30] && !finalFlags.ContainsKey(40), "Protection must match Games, including a base-false/runtime-true case like Crimson Desert.");
            Check((await repository.GetEffectiveProtectionByAppIdsAsync(Enumerable.Range(1, 1700).ToArray())).Count == 7, "Protection lookup must support multiple SQLite parameter chunks.");
            foreach (var payload in new[] { json, "{\"games\":" + json + "}" })
            {
                await File.WriteAllTextAsync(Path.Combine(root, "steam_games.json"), payload);
                var service = new BypassGamesDataService(new NullLogService(), repository, root);
                var entries = await service.GetSteamGamesAsync();
                var denuvo = entries.Where(e => SteamSharingCategories.Matches(e, SteamSharingCategories.BypassId)).ToList();
                var accounts = entries.Where(e => SteamSharingCategories.Matches(e, SteamSharingCategories.AccountId)).ToList();
                Check(entries.Count == 11 && denuvo.Count == 5 && accounts.Count == 6, "Grouping must use final protection instead of the legacy category.");
                Check(denuvo.Select(e => e.Title).ToHashSet().SetEquals(["Catalog Denuvo", "Legacy Account Denuvo", "Effective Overlay Denuvo", "Override Denuvo", "Explicit Denuvo"]), "Protection precedence is wrong.");
                Check(!denuvo.Intersect(accounts).Any() && denuvo.Count + accounts.Count == entries.Count, "No entry may be duplicated or lost.");
                Check(entries.Count(e => e.AppId == 10) == 2, "Distinct accounts sharing an app ID must remain intact.");
                Check(denuvo.Single(e => e.AppId == 20).Category == GameCategory.SteamSharing, "Denuvo entry must keep its original account page and tutorial category.");
                Check(accounts.Single(e => e.Title == "Explicit Account") is { Category: GameCategory.SteamSharing, AktivasiOffline: true, Username: "fixture-b" }, "Account data and original detail category must remain intact.");
                foreach (var entry in entries.Where(e => e.ProtectionOverride is null))
                    Check(entry.HasDenuvo == ((await repository.GetByAppIdAsync(entry.AppId))?.HasDenuvo ?? false), "Classification must match the final Games status for every unmarked entry.");
                Check(accounts.Count(e => e.AppId is 40 or 90 or 95) == 3, "Missing, null, and malformed protection must safely fall back to Akun.");
                Check(entries.Any(e => e.IsPremium) && entries.Any(e => !e.IsPremium), "Tier values must survive classification.");

                var row = accounts.Single(e => e.Title == "Explicit Account");
                service.UpdateCacheItem(new FixEntry
                {
                    AppId = row.AppId, Title = row.Title, Category = row.Category, Username = row.Username,
                    Password = row.Password, PosterUrl = "updated.jpg", ProtectionOverride = row.ProtectionOverride, AktivasiOffline = row.AktivasiOffline
                });
                var updated = await service.GetSteamGamesAsync();
                Check(updated.Single(e => e.Title == row.Title).PosterUrl == "updated.jpg" && updated.Single(e => e.Title == "Catalog Denuvo").PosterUrl == "a.jpg", "Cover updates must not overwrite another account with the same app ID.");
                runtime[50] = new(Protection: false);
                await repository.ReplaceRuntimeOverridesAsync(runtime);
                Check(!(await service.GetSteamGamesAsync()).Single(e => e.AppId == 50).HasDenuvo, "Repeated reads must pick up changed protection without stale classified cache.");
                runtime[50] = new(Protection: true);
                await repository.ReplaceRuntimeOverridesAsync(runtime);
                bootstrap.Unavailable = true;
                var fallback = await service.GetSteamGamesAsync();
                Check(!fallback.Single(e => e.Title == "Catalog Denuvo").HasDenuvo && fallback.Single(e => e.AppId == 70).HasDenuvo, "Unavailable catalog must retain feed protection and send unknown games to Akun.");
                bootstrap.Unavailable = false;
                using var cts = new CancellationTokenSource();
                cts.Cancel();
                try { await service.GetSteamGamesAsync(cts.Token); throw new InvalidOperationException("Cancellation was swallowed."); }
                catch (OperationCanceledException) { }
            }
            var thirdParty = new FixEntry { Category = GameCategory.Ubisoft, HasDenuvo = true, RequiresThirdParty = true };
            Check(!SteamSharingCategories.Matches(thirdParty, SteamSharingCategories.BypassId) &&
                !SteamSharingCategories.Matches(thirdParty, SteamSharingCategories.ThirdPartyId) &&
                !SteamSharingCategories.Matches(thirdParty, SteamSharingCategories.AccountId), "Non-Steam fixes must stay outside Steam tabs.");
            await CheckWebsiteSourceAsync(root, repository);
            await CheckPosterPriorityAsync(root, repository);
            await CheckVpsApplicationAsync(root, repository);
            await CheckVpsIndexCoverageAsync(root, repository);
            await CheckLocalApplicationAsync(root, repository);
            await CheckThirdPartyClassificationAsync(root, repository);
            Console.WriteLine("Steam Sharing self-check passed: local protection/overrides, JSON precedence, unknown fallback, original detail categories, duplicate accounts, refresh, and cancellation.");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (!string.Equals(Path.GetDirectoryName(Path.GetFullPath(root)), tempBase, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Unexpected fixture cleanup path.");
            Directory.Delete(root, true);
        }
    }

    private static void CheckPagination()
    {
        var steam = Enumerable.Range(1, 1078).Select(id => new FixEntry
        {
            AppId = id, Title = $"Game {id:0000}", Category = GameCategory.SteamAccount,
            UsesSteamSharingWebsite = true, HasDenuvo = id % 2 == 0, IsPremium = id % 3 == 0
        }).ToArray();
        var legacy = new FixEntry { AppId = 1, Title = "Legacy", Category = GameCategory.Ubisoft };
        var index = new BypassListingIndex([legacy], steam);
        var allIds = new List<int>();
        for (var number = 1; number <= 9; number++)
        {
            var page = index.GetPage(SteamSharingCategories.AccountId, "", true, true, number, 60);
            Check(page.TotalCount == 539 && page.TotalPages == 9 && page.Items.Count <= 60,
                "Pagination must cap cards and calculate page count after category filtering.");
            allIds.AddRange(page.Items.Select(entry => entry.AppId));
        }
        Check(allIds.Count == 539 && allIds.Distinct().Count() == 539, "Pagination lost or duplicated games across pages.");
        Check(index.GetPage(SteamSharingCategories.BypassId, "", true, true, 4, 30) is { TotalPages: 1, Page: 1, TotalCount: 539, Items.Count: 539 },
            "Denuvo must remain unpaginated.");
        var thirdPartyIndex = new BypassListingIndex(Enumerable.Range(1, 177).Select(id => new FixEntry
            { AppId = id, Title = $"Third party {id}", Category = GameCategory.Ubisoft }).ToArray(), []);
        Check(thirdPartyIndex.GetPage("all", "", true, true, 8, 60) is { TotalPages: 1, Items.Count: 177 },
            "Third-party Bypass must remain unpaginated.");
        var daily = index.GetPage(SteamSharingCategories.AccountId, "", true, true, 1, 60, 20261104);
        var repeated = index.GetPage(SteamSharingCategories.AccountId, "", true, true, 1, 60, 20261104);
        var tomorrow = index.GetPage(SteamSharingCategories.AccountId, "", true, true, 1, 60, 20261105);
        Check(daily.Items.Select(e => e.AppId).SequenceEqual(repeated.Items.Select(e => e.AppId)) &&
            !daily.Items.Select(e => e.AppId).SequenceEqual(tomorrow.Items.Select(e => e.AppId)),
            "Account shuffle must be stable within a day and rotate on another day.");
        Check(index.GetPage(SteamSharingCategories.BypassId, "", true, true, 1, 60, 20261104).Items.Select(e => e.AppId).SequenceEqual(
            index.GetPage(SteamSharingCategories.BypassId, "", true, true, 1, 60, 20261105).Items.Select(e => e.AppId)), "Denuvo must not be shuffled.");
        var unknown = new FixEntry { AppId = 9999999, Title = "App 9999999", Category = GameCategory.SteamAccount };
        var withUnknown = new BypassListingIndex([], steam.Concat([unknown]).ToArray());
        Check(withUnknown.GetPage(SteamSharingCategories.AccountId, "", true, true, 9, 60, 20261104).Items.Last().AppId == unknown.AppId,
            "App-ID-only entries must follow named games on the last page.");
        var appSearch = index.GetPage(SteamSharingCategories.AccountId, "1077", true, true, 99, 60);
        Check(appSearch.Items.Single().AppId == 1077 && appSearch.Page == 1, "App ID search must find games outside the active page and clamp the page.");
        var titleSearch = index.GetPage(SteamSharingCategories.BypassId, "game 1078", true, true, 1, 30);
        Check(titleSearch.Items.Single().AppId == 1078, "Global normalized title search failed.");
        foreach (var category in new[] { SteamSharingCategories.AccountId, SteamSharingCategories.BypassId })
        {
            var baseline = index.GetPage(category, "", true, true, 1, 60);
            Check(baseline.Items.Any(entry => entry.IsPremium) && baseline.Items.Any(entry => !entry.IsPremium),
                "Steam Sharing must preserve original game tier data independently of hidden card badges and Premium-only access.");
            foreach (var filters in new[] { (false, true), (true, false), (false, false) })
            {
                var result = index.GetPage(category, "", filters.Item1, filters.Item2, 1, 60);
                Check(result.TotalCount == 539 && result.Items.SequenceEqual(baseline.Items),
                    "Hidden tier filters from another category must not remove Steam Sharing cards or change their payloads.");
            }
        }
        Check(!steam[0].IsPremium && !legacy.IsPremium, "The listing must preserve the original tiers outside Steam Sharing.");
        Check(index.GetPage("all", "", false, false, 10, 60) is { TotalCount: 0, Page: 1, TotalPages: 1 },
            "Third-party Bypass must retain the existing tier filtering behavior.");
        var steamThirdParty = steam.Take(12).Select(entry => new FixEntry
        {
            AppId = entry.AppId, Title = entry.Title, Category = entry.Category,
            RequiresThirdParty = true, HasDenuvo = entry.HasDenuvo, IsPremium = entry.IsPremium
        }).ToArray();
        var steamThirdPartyPage = new BypassListingIndex([], steamThirdParty)
            .GetPage(SteamSharingCategories.ThirdPartyId, "", false, false, 1, 60);
        Check(steamThirdPartyPage.TotalCount == 12 && steamThirdPartyPage.Items.All(entry =>
            ReferenceEquals(entry, steamThirdParty.Single(source => source.AppId == entry.AppId))),
            "Steam Sharing 3rd-Party must ignore hidden filters and preserve original tier/account payloads too.");
        Check(index.GetPage("ubisoft", "1", true, false, 1, 30).Items.Single() == legacy, "Third-party App ID search must retain the original account payload.");
        var duplicates = new BypassListingIndex([], [steam[0], new FixEntry { AppId = 1, Title = "Second account", Category = GameCategory.SteamSharing }]);
        Check(duplicates.GetPage(SteamSharingCategories.AccountId, "1", true, true, 1, 60).TotalCount == 2,
            "Pagination must preserve separate legacy accounts sharing the same App ID.");
        Console.WriteLine("Bypass pagination self-check passed: 1078 indexed games, bounded pages, global App ID/title search, filters, clamping, and duplicate accounts.");
    }

    private static async Task CreateCatalogAsync(string path)
    {
        await using var connection = new SqliteConnection($"Data Source={path}");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE games(appid INTEGER PRIMARY KEY, name TEXT, normalized_name TEXT, library_capsule TEXT,
                genre TEXT, price_normalized INTEGER, price_display TEXT, protection INTEGER, tier TEXT, pc_requirements TEXT);
            INSERT INTO games VALUES
                (10,'a','a','a.jpg','[]',0,'Free',1,'standard','{}'),
                (20,'b','b','b.jpg','[]',0,'Free',1,'standard','{}'),
                (30,'c','c','c.jpg','[]',0,'Free',0,'standard','{}'),
                (50,'d','d','d.jpg','[]',0,'Free',0,'standard','{}'),
                (60,'e','e','e.jpg','[]',0,'Free',1,'standard','{}'),
                (70,'f','f','f.jpg','[]',0,'Free',0,'standard','{}'),
                (80,'g','g','g.jpg','[]',0,'Free',1,'standard','{}');
            CREATE TABLE catalog_runtime_overrides(appid INTEGER PRIMARY KEY, name TEXT, normalized_name TEXT,
                library_capsule TEXT, genre TEXT, price_normalized INTEGER, price_display TEXT, protection INTEGER, tier TEXT);
            CREATE TABLE catalog_meta(key TEXT PRIMARY KEY, value TEXT NOT NULL);
            INSERT INTO catalog_meta VALUES ('catalog_version','1');
            """;
        await command.ExecuteNonQueryAsync();
    }

    private static async Task CheckThirdPartyClassificationAsync(string root, SqliteCatalogRepository repository)
    {
        await repository.ApplyPatchAsync(new CatalogPatch(2, 1, 2,
            [new CatalogPatchGame(10, "a", "a", "a.jpg", "[]", 0, "Free", true, "standard", "{}", true, true),
             new CatalogPatchGame(20, "b", "b", "b.jpg", "[]", 0, "Free", true, "standard", "{}", false, true)], []));

        var feed = Path.Combine(root, "third-party-website.json");
        await File.WriteAllTextAsync(feed, "[10,20,30,999]");
        var website = new SteamSharingWebsiteSource(new NullLogService(), repository, feed, feed);
        var service = new BypassGamesDataService(new NullLogService(), repository, root, website);
        var entries = await service.GetSteamGamesAsync();
        var thirdParty = entries.Where(e => SteamSharingCategories.Matches(e, SteamSharingCategories.ThirdPartyId)).ToList();
        Check(thirdParty.Count == 5 && thirdParty.All(e => e.AppId is 10 or 20), "Both Steam sources must use 3rd-Party classification.");
        Check(thirdParty.Single(e => e.AppId == 10 && e.UsesSteamSharingWebsite).CopyForListing("cover.jpg", true) is
            { HasDenuvo: true, RequiresThirdParty: true }, "A 3rd-Party entry must retain its independent Denuvo status after cover hydration.");
        Check(thirdParty.Where(e => e.AppId == 20).All(e => !e.HasDenuvo) &&
            entries.Where(e => e.AppId is 30 or 999).All(e => SteamSharingCategories.Matches(e, SteamSharingCategories.AccountId)),
            "A known non-Denuvo entry and absent v2 flags must not inherit broad legacy protection.");
        Check(new BypassListingIndex([], entries).GetPage(SteamSharingCategories.ThirdPartyId, "", true, true, 2, 1).Items.Count == 5,
            "3rd-Party results must stay unpaginated.");

        await repository.ReplaceRuntimeOverridesAsync(new Dictionary<int, CatalogRuntimeOverride>
        {
            [10] = new(RequiresThirdParty: false), [20] = new(HasDenuvo: true, RequiresThirdParty: false),
            [999] = new(RequiresThirdParty: true)
        });
        entries = await service.GetSteamGamesAsync();
        Check(entries.Single(e => SteamSharingCategories.Matches(e, SteamSharingCategories.ThirdPartyId)).AppId == 999 &&
            SteamSharingCategories.Matches(entries.Single(e => e.AppId == 20 && e.UsesSteamSharingWebsite), SteamSharingCategories.BypassId),
            "Explicit false and true catalog overrides must move games between tabs.");
        await repository.ReplaceRuntimeOverridesAsync(new Dictionary<int, CatalogRuntimeOverride>());
        Check((await service.GetSteamGamesAsync()).Any(e => SteamSharingCategories.Matches(e, SteamSharingCategories.ThirdPartyId)),
            "Removing a manual override must restore the generated classification.");
    }

    private static async Task CheckWebsiteSourceAsync(string root, SqliteCatalogRepository repository)
    {
        Check(SteamSharingWebsiteRules.ParseAppIds("[10,60,10,0,-1,\"70\",{},999]").SequenceEqual([10,60,999]), "Website source must use positive unique numeric App IDs only.");
        Check(SteamSharingWebsiteRules.IsGameUri("https://sharing.nexaplayid.store/steam-sharing/3751950?embed=1", 3751950), "Expected game URL was rejected.");
        foreach (var value in new[] { "http://sharing.nexaplayid.store/steam-sharing/1", "https://sharing.nexaplayid.store.evil.test/steam-sharing/1", "https://sharing.nexaplayid.store:444/steam-sharing/1", "https://user:pass@sharing.nexaplayid.store/steam-sharing/1" })
            Check(!SteamSharingWebsiteRules.IsTrustedOrigin(value), "Website credentials must be restricted to the exact HTTPS origin.");
        Check(!SteamSharingWebsiteRules.IsGameUri("https://sharing.nexaplayid.store/steam-sharing/20", 10), "Another game must not silently replace the native detail page.");

        var seed = Path.Combine(root, "website-seed.json");
        var editable = Path.Combine(root, "website-runtime.json");
        await File.WriteAllTextAsync(seed, "[10,60,999]");
        var source = new SteamSharingWebsiteSource(new NullLogService(), repository, editable, seed);
        var websiteGames = await source.GetGamesAsync();
        Check(websiteGames.All(entry => entry.PosterUrl is null), "Website availability index must not eagerly hydrate posters.");
        Check(File.Exists(editable) && websiteGames.Count == 3 && websiteGames.All(entry => entry.UsesSteamSharingWebsite && entry.Username is null && entry.Password is null), "Website entries must come from the editable App ID source without embedded account payloads.");
        Check(!websiteGames.Single(entry => entry.AppId == 60).HasDenuvo && !websiteGames.Single(entry => entry.AppId == 999).HasDenuvo, "Website availability must not turn non-Denuvo or unknown App IDs into Denuvo.");
        var service = new BypassGamesDataService(new NullLogService(), repository, root, source);
        var merged = await service.GetSteamGamesAsync();
        var variants = merged.Where(entry => entry.AppId == 10).ToList();
        Check(variants.Single(entry => entry.UsesSteamSharingWebsite).PosterUrl == "a.jpg",
            "Website card must use the first matching steam_games custom poster.");
        Check(variants.Count == 3 && variants.Count(entry => entry.UsesSteamSharingWebsite) == 1 &&
            variants.Where(entry => !entry.UsesSteamSharingWebsite).Select(entry => entry.Username).ToHashSet()
                .SetEquals(["fixture-a", "fixture-b"]),
            "An App ID shared by both sources must keep one website card and every distinct legacy account.");
        var listing = new BypassListingIndex([], merged);
        Check(listing.GetPage(SteamSharingCategories.BypassId, "10", false, true, 1, 60).Items.Count(entry => entry.AppId == 10) == 2 &&
            listing.GetPage(SteamSharingCategories.AccountId, "10", false, true, 1, 60).Items.Single(entry => entry.AppId == 10).Category == GameCategory.SteamSharing,
            "App ID search and Premium filtering must preserve all variants in their protection tabs.");
        Check(merged.Single(entry => entry.AppId == 20).UsesSteamSharingWebsite == false, "Other legacy detail pages must remain available.");
        Check(SteamSharingCategories.Matches(merged.Single(entry => entry.AppId == 60 && entry.UsesSteamSharingWebsite), SteamSharingCategories.AccountId), "Website non-Denuvo game must enter Akun.");
        Check((await repository.GetByAppIdAsync(60))?.HasDenuvo == false, "Reading website availability must not modify the Games protection status.");
        await File.WriteAllTextAsync(editable, "[10]");
        merged = await service.GetSteamGamesAsync();
        Check(merged.All(entry => entry.AppId != 999) && !merged.Single(entry => entry.AppId == 60).UsesSteamSharingWebsite, "Removing an App ID must remove only its website route and retain the legacy entry.");
        await File.WriteAllTextAsync(editable, "[]");
        Check((await service.GetSteamGamesAsync()).All(entry => !entry.UsesSteamSharingWebsite), "An empty source must disable all website entries without restoring sample IDs.");
        Check((await File.ReadAllTextAsync(seed)) == "[10,60,999]", "Runtime edits must not rewrite the bundled seed.");
        Console.WriteLine("Steam website source self-check passed: add/remove, deduplication, category isolation, legacy routing, and exact-origin authentication scope.");
    }

    private static async Task CheckVpsApplicationAsync(string root, SqliteCatalogRepository repository)
    {
        const string origin = "https://sharing.nexaplayid.store";
        const string selected = "11111111-1111-4111-8111-111111111111";
        var feed = Path.Combine(root, "vps-website.json");
        await File.WriteAllTextAsync(feed, "[10,60,999]");
        var source = new SteamSharingWebsiteSource(new NullLogService(), repository, feed, feed, useVpsAppPages: true);
        var cards = await source.GetGamesAsync();
        Check(cards.Count == 3 && cards.All(c => c.SharingAppAccess is { Origin: origin, AccessId: null } && c.Username is null && c.Password is null),
            "VPS cards must use backend defaults without fetching/copying account credentials into the listing.");
        var access = cards.Single(c => c.AppId == 10).SharingAppAccess!;
        var initial = SteamSharingWebsiteRules.GetAppUri(10, access, "accounts");
        Check(initial.AbsoluteUri == origin + "/app/v1/steam-sharing/10?panel=accounts", "First VPS load must leave default access selection to the backend.");
        access.SelectedAccessId = selected;
        Check(SteamSharingWebsiteRules.IsAppUri(initial.AbsoluteUri, 10, access, "accounts", allowAccessSelection: true),
            "Messages from the original default document must remain valid after ready stores the selected access.");
        Check(SteamSharingWebsiteRules.GetAppUri(10, access, "accounts").Query.Contains(selected) &&
            !SteamSharingWebsiteRules.GetAppUri(10, access, "guide").Query.Contains(selected), "Reload must retain the selected account access; guides stay game-level.");
        var reloaded = await source.GetGamesAsync();
        Check(ReferenceEquals(access, reloaded.Single(c => c.AppId == 10).SharingAppAccess) &&
            reloaded.Single(c => c.AppId == 60).SharingAppAccess!.SelectedAccessId is null,
            "Listing refresh must preserve selection per App ID without sharing it with another game.");
        foreach (var bad in new[] { "http://sharing.nexaplayid.store", origin + ":444", origin + "/path", origin + "?x=1", origin + "#x", "https://sharing.nexaplayid.store.evil.test", "https://user:pass@sharing.nexaplayid.store" })
            Check(!SteamSharingWebsiteRules.IsVpsAppOrigin(bad), "VPS application origin must be the exact configured HTTPS authority and root.");
        foreach (var bad in new[] { initial.AbsoluteUri.Replace("/10?", "/60?"), initial.AbsoluteUri.Replace("accounts", "full"), initial.AbsoluteUri + "&access=invalid", initial.AbsoluteUri + "&extra=1", initial.AbsoluteUri + "#x" })
            Check(!SteamSharingWebsiteRules.IsAppUri(bad, 10, access, "accounts", allowAccessSelection: true), "Default VPS selection must not weaken page/message validation.");
        foreach (var reference in new[] { new SteamSharingAppAccess(origin, "invalid"), new SteamSharingAppAccess("http://localhost:8027") })
        {
            var rejected = false;
            try { SteamSharingWebsiteRules.GetAppUri(10, reference, "accounts"); }
            catch (ArgumentException) { rejected = true; }
            Check(rejected, "An invalid explicit access or an unpinned local reference must not fall back to default accounts.");
        }
        var merged = await new BypassGamesDataService(new NullLogService(), repository, root, source).GetSteamGamesAsync();
        Check(merged.Any(c => c.AppId == 10 && c.SharingAppAccess is not null) &&
            merged.Any(c => c.AppId == 10 && !c.UsesSteamSharingWebsite) &&
            merged.Where(c => !c.UsesSteamSharingWebsite).All(c => c.SharingAppAccess is null), "VPS website cards must coexist with the original JSON account mechanism.");
        Check((await new SteamSharingWebsiteSource(new NullLogService(), repository, feed, feed).GetGamesAsync()).All(c => c.SharingAppAccess is null), "Legacy source mode must remain available.");
        Console.WriteLine("VPS application self-check passed: lazy defaults, retained selection, exact origins/URLs, default-document messages, and independent JSON/legacy sources.");
    }

    private static async Task CheckVpsIndexCoverageAsync(string root, SqliteCatalogRepository repository)
    {
        var folder = Path.Combine(root, "vps-index-coverage");
        Directory.CreateDirectory(folder);
        var feed = Path.Combine(folder, "appids.json");
        await File.WriteAllTextAsync(feed, "[10]");
        const string access = "11111111-1111-4111-8111-111111111111";
        const string account = "22222222-2222-4222-8222-222222222222";
        var payload = $$"""{"api_version":1,"cards":[{"appid":60,"access_id":"{{access}}","account_id":"{{account}}"}]}""";
        var source = new SteamSharingWebsiteSource(new NullLogService(), repository, feed, feed,
            useVpsAppPages: true, cardLoader: _ => Task.FromResult(payload));
        var cards = await source.GetGamesAsync();
        Check(cards.Select(c => c.AppId).ToHashSet().SetEquals([60]) &&
            cards.Single(c => c.AppId == 60).SharingAppAccess is { AccessId: access, AccountId: account },
            "The current VPS index must include new games and exclude retired feed-only website cards, keeping pinned identities.");
        Check(cards.All(c => c.Username is null && c.Password is null), "Live index hydration must keep account credentials out of listing cards.");
        await File.WriteAllTextAsync(feed, "[]");
        Check((await source.GetGamesAsync()).Single().AppId == 60,
            "An empty App ID feed must not suppress games present in the VPS index.");
        File.Delete(feed);
        var cached = new SteamSharingWebsiteSource(new NullLogService(), repository, feed, feed,
            useVpsAppPages: true, cardLoader: _ => Task.FromException<string>(new HttpRequestException("Fixture offline")));
        Check((await cached.GetGamesAsync()).Single().AppId == 60,
            "A missing feed and temporary VPS failure must retain the cached VPS account index.");
        await File.WriteAllTextAsync(feed, "[10]");
        var empty = new SteamSharingWebsiteSource(new NullLogService(), repository, feed, feed,
            useVpsAppPages: true, cardLoader: _ => Task.FromResult("{\"api_version\":1,\"cards\":[]}"));
        Check((await empty.GetGamesAsync()).Count == 0, "A successful empty VPS index must not resurrect retired feed cards.");
        var offlineFolder = Path.Combine(folder,"uncached");Directory.CreateDirectory(offlineFolder);
        var offlineFeed = Path.Combine(offlineFolder,"appids.json");await File.WriteAllTextAsync(offlineFeed,"[10]");
        var offline = new SteamSharingWebsiteSource(new NullLogService(), repository, offlineFeed, offlineFeed,
            useVpsAppPages: true, cardLoader: _ => Task.FromException<string>(new HttpRequestException("Fixture offline")));
        Check((await offline.GetGamesAsync()).Single().AppId == 10, "The original feed remains available when no live or cached VPS index exists.");
        var manualPayload = $$"""{"api_version":1,"cards":[{"appid":60,"access_id":"{{access}}","account_id":"{{account}}","category":"denuvo"},{"appid":60,"access_id":"{{account}}","account_id":"{{access}}","category":"third-party"},{"appid":60,"access_id":"33333333-3333-4333-8333-333333333333","account_id":"{{account}}","category":"regular"}]}""";
        var manualSource=new SteamSharingWebsiteSource(new NullLogService(),repository,feed,feed,
            useVpsAppPages:true,cardLoader:_=>Task.FromResult(manualPayload));
        var manualCards=await manualSource.GetGamesAsync();
        Check(manualCards.Count==3 && manualCards.Count(c=>c.HasDenuvo&&!c.RequiresThirdParty)==1 &&
            manualCards.Count(c=>c.RequiresThirdParty&&!c.HasDenuvo)==1 && manualCards.Count(c=>!c.HasDenuvo&&!c.RequiresThirdParty)==1,
            "Manual categories must remain per-card for the same AppID and override catalog defaults without affecting other accounts.");
        Check(manualCards.Select(c=>c.CopyForListing("fixture-poster",true)).Count(c=>c.RequiresThirdParty)==1,
            "Cover hydration must preserve the chosen manual card category.");
        Check((await new SteamSharingWebsiteSource(new NullLogService(), repository, feed, feed).GetGamesAsync()).Single().AppId == 10,
            "Legacy website mode must continue using only its configured App ID feed.");
        Console.WriteLine("VPS index coverage self-check passed: new claimed games, pinned identities, empty/missing feed, offline cache and legacy isolation.");
    }

    private static async Task CheckLocalApplicationAsync(string root, SqliteCatalogRepository repository)
    {
        var manifest = Path.Combine(root, "local-app.json");
        var website = Path.Combine(root, "local-app-website.json");
        await File.WriteAllTextAsync(website, "[10]");
        const string first = "11111111-1111-4111-8111-111111111111";
        const string second = "22222222-2222-4222-8222-222222222222";
        var json = $$"""{"version":1,"origin":"http://127.0.0.1:8027","entries":[{"appid":10,"access_id":"{{first}}","label":"Lokal A"},{"appid":10,"access_id":"{{second}}","label":"Lokal B"},{"appid":10,"access_id":"{{first}}"},{"appid":60,"access_id":"{{first}}"}]}""";
        await File.WriteAllTextAsync(manifest, json);
        var source = new SteamSharingWebsiteSource(new NullLogService(), repository, website, website, manifest);
        var cards = await source.GetGamesAsync();
        Check(cards.Count == 4 && cards.Count(e => e.SharingAppAccess is not null) == 3, "Local manifest must deduplicate access identities, not App IDs.");
        Check(cards.All(e => e.Username is null && e.Password is null), "Local cards must hold references without credentials.");
        Check(new FixEntry { AppId = 999, Title = "App 999 · Lokal A", SharingAppAccess = new("http://localhost:8027", first) }.IsAppIdOnly,
            "Local labels must not promote unknown App IDs ahead of named games.");
        var a = cards.Single(e => e.SharingAppAccess?.AccessId == first && e.AppId == 10);
        var b = cards.Single(e => e.SharingAppAccess?.AccessId == second);
        Check(a.HasDenuvo && b.HasDenuvo && !cards.Single(e => e.AppId == 60).HasDenuvo, "Local references must keep SQLite classification.");
        Check(ReferenceEquals(a.CopyForListing("poster", true).SharingAppAccess, a.SharingAppAccess), "Cover hydration must preserve access selection.");
        var uri = SteamSharingWebsiteRules.GetAppUri(10, a.SharingAppAccess!, "accounts");
        Check(SteamSharingWebsiteRules.IsAppUri(uri.AbsoluteUri.Replace(first, second), 10, a.SharingAppAccess!, "accounts", allowAccessSelection: true) &&
            !SteamSharingWebsiteRules.IsAppUri(uri.AbsoluteUri + "&extra=1", 10, a.SharingAppAccess!, "accounts", allowAccessSelection: true),
            "A selector UUID change must remain valid while duplicate/unknown query values stay rejected.");
        Check(uri.AbsoluteUri.Contains(first) && !SteamSharingWebsiteRules.GetAppUri(10, a.SharingAppAccess!, "guide").Query.Contains(first), "Account route must pin its access; guides are game-level.");
        foreach (var bad in new[] { "http://127.0.0.1.evil.test:8027", "http://localhost.evil.test:8027", "http://192.168.1.1:8027", "https://example.test", "http://user:pass@localhost:8027", "http://localhost:8027/path", "http://localhost:8027/?x=1" })
            Check(!SteamSharingWebsiteRules.IsLocalAppOrigin(bad), "Local origin parser accepted an unauthorized endpoint.");
        foreach (var bad in new[] { uri.AbsoluteUri.Replace(":8027", ":8028"), uri.AbsoluteUri.Replace("/10?", "/20?"), uri.AbsoluteUri.Replace("accounts", "full"), uri.AbsoluteUri + "#other", "https://example.test/" })
            Check(!SteamSharingWebsiteRules.IsAppUri(bad, 10, a.SharingAppAccess!, "accounts"), "Application route must reject another origin, path or panel.");
        using var valid = System.Text.Json.JsonDocument.Parse("""{"protocol":"nexaplay-sharing","version":1,"appid":10,"kind":"ready"}""");
        Check(SteamSharingWebsiteRules.IsAppMessage(valid.RootElement, 10), "Valid v1 bridge message rejected.");
        foreach (var bad in new[] { "null", "[]", "{}", "{\"protocol\":\"nexaplay-sharing\",\"version\":\"1\",\"appid\":10}", "{\"protocol\":\"nexaplay-sharing\",\"version\":2,\"appid\":10}", "{\"protocol\":\"nexaplay-sharing\",\"version\":1,\"appid\":20}" })
        {
            using var message = System.Text.Json.JsonDocument.Parse(bad);
            Check(!SteamSharingWebsiteRules.IsAppMessage(message.RootElement, 10), "Bridge accepted a malformed/wrong-version/wrong-game envelope.");
        }
        a.SharingAppAccess!.SelectedAccessId = second;
        var sameCards = await source.GetGamesAsync();
        Check(ReferenceEquals(sameCards.Single(e => e.SharingAppAccess?.AccessId == first && e.AppId == 10).SharingAppAccess, a.SharingAppAccess) &&
            SteamSharingWebsiteRules.GetAppUri(10, a.SharingAppAccess, "full").Query.Contains(second), "Unchanged manifest and Back must retain selected access.");
        var service = new BypassGamesDataService(new NullLogService(), repository, root, source);
        var merged = await service.GetSteamGamesAsync();
        Check(merged.Count(e => e.AppId == 10) == 5 && merged.Count(e => e.AppId == 10 && e.SharingAppAccess is not null) == 2, "Local, legacy website and JSON account cards must coexist.");
        var index = new BypassListingIndex([], merged);
        Check(index.GetPage(SteamSharingCategories.BypassId, "lokal", false, true, 9, 1).Items.Count == 2 &&
            index.GetPage(SteamSharingCategories.AccountId, "60", false, true, 9, 1).Page <= index.GetPage(SteamSharingCategories.AccountId, "60", false, true, 9, 1).TotalPages,
            "Trial cards must keep Denuvo unpaginated and Akun paginated.");
        await service.RefreshAsync();
        Check((await service.GetSteamGamesAsync()).Count(e => e.SharingAppAccess is not null) == 3, "Refresh must not merge same-App-ID accesses.");
        await File.WriteAllTextAsync(manifest, json.Replace("http://127.0.0.1:8027", "https://example.test"));
        Check((await source.GetGamesAsync()).All(e => e.SharingAppAccess is null), "Invalid manifest must not retain stale trial cards or redirect them to default accounts.");
        File.Delete(manifest);
        Check((await source.GetGamesAsync()).Count == 1, "Missing local config must preserve the legacy website source.");
        Console.WriteLine("Application v1 self-check passed: explicit local references, duplicate cards, hydration/Back/refresh, source isolation, exact URLs and protocol validation.");
    }

    private static async Task CheckPosterPriorityAsync(string root, SqliteCatalogRepository repository)
    {
        var directory = Path.Combine(root, "poster-priority"); Directory.CreateDirectory(directory);
        const string json = """
        [
          {"appid":10,"title":"Native A","poster":"native-a.jpg","username":"fixture-a","password":"fixture","premium":true},
          {"appid":10,"title":"Native B","poster":"native-b.jpg","username":"fixture-b","password":"fixture"},
          {"appid":20,"title":"A No art","poster":"NO CONTENT","username":"fixture","password":"fixture"},
          {"appid":20,"title":"B Has art","poster":"native-20.jpg","username":"fixture","password":"fixture"},
          {"appid":30,"title":"Empty art","poster":" ","username":"fixture","password":"fixture"},
          {"appid":30,"title":"Placeholder","poster":" no content ","username":"fixture","password":"fixture"},
          {"appid":50,"title":"Blank art","poster":"","username":"fixture","password":"fixture"}
        ]
        """;
        var path = Path.Combine(directory, "steam_games.json"); await File.WriteAllTextAsync(path, json);
        var access = new SteamSharingAppAccess("https://sharing.nexaplayid.store", "11111111-1111-4111-8111-111111111111", "22222222-2222-4222-8222-222222222222")
        { SelectedAccessId = "33333333-3333-4333-8333-333333333333" };
        var website = new PosterWebsite([
            new() { AppId = 10, Title = "Website selected account", Publisher = "Website", Category = GameCategory.SteamAccount,
                PosterUrl = "website-old.jpg", UsesSteamSharingWebsite = true, SharingAppAccess = access, HasDenuvo = true,
                RequiresThirdParty = true, IsPremium = false, AktivasiOffline = true, DapatkanKode = true },
            new() { AppId = 10, Title = "Website second account", Category = GameCategory.SteamAccount, UsesSteamSharingWebsite = true },
            new() { AppId = 20, Title = "Website second match", Category = GameCategory.SteamAccount, UsesSteamSharingWebsite = true },
            new() { AppId = 30, Title = "Website own fallback", PosterUrl = "keep-website.jpg", Category = GameCategory.SteamAccount, UsesSteamSharingWebsite = true },
            new() { AppId = 40, Title = "No native match", Category = GameCategory.SteamAccount, UsesSteamSharingWebsite = true },
            new() { AppId = 50, Title = "Matching blank native", Category = GameCategory.SteamAccount, UsesSteamSharingWebsite = true }
        ]);
        var service = new BypassGamesDataService(new NullLogService(), repository, directory, website);
        var merged = await service.GetSteamGamesAsync();
        Check(merged.Count == 13 && merged.Count(e => e.UsesSteamSharingWebsite) == 6, "Poster matching must retain every account variant.");
        Check(merged.Where(e => e.UsesSteamSharingWebsite && e.AppId == 10).All(e => e.PosterUrl == "native-a.jpg"), "All matching website account cards must use the stable native poster.");
        var card = merged.Single(e => e.Title == "Website selected account");
        Check(card.UsesSteamSharingWebsite && card.Category == GameCategory.SteamAccount && card.HasDenuvo && card.RequiresThirdParty && !card.IsPremium,
            "Artwork must not copy native tier/protection/category over website data.");
        Check(card.Username is null && card.Password is null && card.AktivasiOffline && card.DapatkanKode && card.Publisher == "Website",
            "Native credentials/flags leaked into a website card.");
        Check(ReferenceEquals(card.SharingAppAccess, access) && card.SharingAppAccess.SelectedAccessId == access.SelectedAccessId,
            "Cover matching lost the selected website account reference.");
        Check(SteamSharingWebsiteRules.GetAppUri(card.AppId, card.SharingAppAccess!, "accounts").Query.Contains(access.SelectedAccessId!),
            "Matched art changed website navigation selection.");
        Check(merged.Single(e => e.Title == "Native A").PosterUrl == "native-a.jpg" && merged.Single(e => e.Title == "Native B").PosterUrl == "native-b.jpg",
            "Existing native account posters must remain independent.");
        Check(merged.Single(e => e.UsesSteamSharingWebsite && e.AppId == 20).PosterUrl == "native-20.jpg", "A placeholder must not hide a later valid native poster.");
        Check(merged.Single(e => e.UsesSteamSharingWebsite && e.AppId == 30).PosterUrl == "keep-website.jpg", "Empty/NO CONTENT native art must preserve the current website fallback.");
        Check(merged.Single(e => e.UsesSteamSharingWebsite && e.AppId == 40).PosterUrl is null && merged.Single(e => e.UsesSteamSharingWebsite && e.AppId == 50).PosterUrl is null,
            "Missing/blank native art must leave the metadata hydration path intact.");
        Check(website.Entries[0].PosterUrl == "website-old.jpg" && website.Entries[1].PosterUrl is null,
            "Poster matching mutated the independent website source cache.");
        var native = merged.Single(e => e.Title == "Native A"); service.UpdateCacheItem(native.CopyForListing("updated-native.jpg", native.IsPremium));
        Check((await service.GetSteamGamesAsync()).Where(e => e.UsesSteamSharingWebsite && e.AppId == 10).All(e => e.PosterUrl == "updated-native.jpg"),
            "Repeated reads must pick up the current native poster instead of a stale merged cover.");
        Check(await File.ReadAllTextAsync(path) == json, "Artwork priority rewrote steam_games.json.");
        Console.WriteLine("Steam Sharing artwork checks passed: 13 assertions; exact AppID match, duplicates, fallback, refresh, account routing and source preservation.");
    }
    private sealed class PosterWebsite(IReadOnlyList<FixEntry> entries) : ISteamSharingWebsiteSource
    {
        public IReadOnlyList<FixEntry> Entries => entries;
        public Task<IReadOnlyList<FixEntry>> GetGamesAsync(CancellationToken ct = default) => Task.FromResult(entries);
        public Task<int> ResolvePlayGuideAppIdAsync(int appId, CancellationToken ct = default) => throw new Exception("Poster resolution must not fetch guides.");
    }

    private sealed class FixtureBootstrap(string path) : ICatalogBootstrapService
    {
        public string BundledSeedPath => path;
        public string RuntimeDatabasePath => path;
        public bool Unavailable { get; set; }
        public Task EnsureReadyAsync(CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            return Unavailable ? Task.FromException(new InvalidDataException("Fixture catalog unavailable.")) : Task.CompletedTask;
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
