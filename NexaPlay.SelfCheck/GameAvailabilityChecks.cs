using NexaPlay.Core.Enums;
using NexaPlay.Core.Helpers;
using NexaPlay.Core.Models;
using NexaPlay.Presentation.Helpers;

internal static class GameAvailabilityChecks
{
    internal static void Run()
    {
        var checks = 0;
        void Check(bool valid, string message) { checks++; if (!valid) throw new Exception("Game availability: " + message); }
        const int id = 1938090;
        var bypass = new FixEntry { AppId = 4435490, TargetAppId = id, Category = GameCategory.Other };
        var exact = new FixEntry { AppId = id, Category = GameCategory.Ubisoft };
        // These flags represent all three tabs. The Games label alone controls the warning.
        foreach (var category in new[] { GameCategory.SteamAccount, GameCategory.SteamSharing })
        foreach (var flags in new[] { (true, false), (false, true), (true, true), (false, false) })
        {
            var access = new SteamSharingAppAccess("https://fixture.invalid", "access-1", "account-1");
            var first = new FixEntry { AppId = id, Category = category, HasDenuvo = flags.Item1,
                RequiresThirdParty = flags.Item2, Username = "fixture-1", SharingAppAccess = access };
            var second = new FixEntry { AppId = id, Category = category, Username = "fixture-2" };
            var unrelated = new FixEntry { AppId = 19380901, Category = category };
            var steam = new[] { unrelated, first, second };
            var sharingOnly = GameAvailabilityRules.Resolve(id, [], steam);
            Check(sharingOnly.Route == GameAvailabilityRoute.SteamSharing, "tab/category excluded from lookup");
            Check(ReferenceEquals(sharingOnly.Entry, first) && ReferenceEquals(sharingOnly.Entry.SharingAppAccess, access), "duplicate account/access not preserved");
            Check(sharingOnly.NextStep(true, true) == GameAvailabilityStep.WarnSteamSharing, "Denuvo Add Game missing warning");
            Check(sharingOnly.NextStep(true, false) == GameAvailabilityStep.WarnSteamSharing, "Cek Bypass does not share the warning");
            Check(sharingOnly.NextStep(false, true) == GameAvailabilityStep.ContinueAdd, "non-Denuvo Add Game incorrectly gated by sharing category");
            Check(sharingOnly.NextStep(false, false) == GameAvailabilityStep.OpenSteamSharing, "non-Denuvo Cek Bypass added a warning");
            var both = GameAvailabilityRules.Resolve(id, [bypass], steam);
            Check(both.Route == GameAvailabilityRoute.Bypass && ReferenceEquals(both.Entry, bypass), "sharing overrode mapped Bypass");
            Check(both.NextStep(true, true) == GameAvailabilityStep.ContinueAdd, "Bypass availability unnecessarily warned/blocked Add Game");
            Check(both.NextStep(true, false) == GameAvailabilityStep.ShowBypass, "Cek Bypass does not offer Buka Bypass/Add Game");
            Check(GameAvailabilityRules.Resolve(id, [bypass, exact], steam).Entry == exact, "target alias overrode direct Bypass AppID");
        }
        foreach (var category in new[] { GameCategory.Other, GameCategory.Ubisoft, GameCategory.EA, GameCategory.Rockstar, GameCategory.PlayStation, GameCategory.Activision })
        {
            var entry = new FixEntry { AppId = id, Category = category };
            Check(GameAvailabilityRules.Resolve(id, [entry], []).Route == GameAvailabilityRoute.Bypass, "Bypass category was omitted");
        }
        var missing = GameAvailabilityRules.Resolve(id, [], []);
        Check(missing.NextStep(true, true) == GameAvailabilityStep.Unavailable, "unavailable Denuvo Add Game allowed");
        Check(missing.NextStep(true, false) == GameAvailabilityStep.Unavailable, "unavailable Cek Bypass incorrectly resolved");
        Check(missing.NextStep(false, true) == GameAvailabilityStep.ContinueAdd, "non-Denuvo Add Game requires a route");
        var accountInFixFeed = new FixEntry { AppId = id, Category = GameCategory.SteamAccount };
        Check(GameAvailabilityRules.Resolve(id, [accountInFixFeed], []).Route == GameAvailabilityRoute.Unavailable, "account incorrectly treated as file Bypass");
        Check(GameAvailabilityRules.Resolve(id, [], [bypass]).Route == GameAvailabilityRoute.Unavailable, "file fix incorrectly treated as Steam Sharing");
        var targetOnSharing = new FixEntry { AppId = 42, TargetAppId = id, Category = GameCategory.SteamSharing };
        Check(GameAvailabilityRules.Resolve(id, [], [targetOnSharing]).Route == GameAvailabilityRoute.Unavailable, "Steam Sharing aliased target_appid");
        Check(GameAvailabilityRules.Resolve(0, [bypass], [accountInFixFeed]).Entry is null, "invalid AppID resolved");
        Check(GameAvailabilityDialogText.Title(GameAvailabilityRoute.SteamSharing) == "Game Denuvo — Steam Sharing" &&
            GameAvailabilityDialogText.OpenButton(GameAvailabilityRoute.SteamSharing) == "Cek dahulu", "sharing prompt lacks inspection action");
        Check(GameAvailabilityDialogText.Title(GameAvailabilityRoute.Bypass) == "Bypass tersedia" &&
            GameAvailabilityDialogText.OpenButton(GameAvailabilityRoute.Bypass) == "Buka Bypass", "Bypass prompt lacks direct detail action");
        Console.WriteLine($"Denuvo availability/direct-entry self-check passed ({checks} assertions).");
    }
}
