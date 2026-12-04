using NexaPlay.Core.Enums;
using NexaPlay.Core.Models;

namespace NexaPlay.Core.Helpers;

/// <summary>Immutable, small local index. Only returned page entries need poster hydration.</summary>
public sealed class BypassListingIndex
{
    private sealed record Item(FixEntry Entry, string SearchText);
    private readonly Item[] _items;

    public BypassListingIndex(IReadOnlyList<FixEntry> fixes, IReadOnlyList<FixEntry> steam)
    {
        _items = fixes.Where(entry => !entry.IsSteamType).Concat(steam)
            .OrderBy(entry => entry.Title.Replace("®", "").Replace("™", "").Replace(":", "").Trim(),
                StringComparer.OrdinalIgnoreCase)
            .Select(entry => new Item(entry, $"{entry.Title} {entry.Publisher} {entry.AppId}".NormalizeForSearch()))
            .ToArray();
    }

    public BypassListingPage GetPage(string category, string search, bool standard, bool premium, int page, int pageSize, int daySeed = 0)
    {
        pageSize = Math.Clamp(pageSize, 1, 120);
        var query = search.NormalizeForSearch();
        var steam = SteamSharingCategories.IsSteamCategory(category);
        var categoryEnum = category switch
        {
            "ubisoft" => GameCategory.Ubisoft, "ea" => GameCategory.EA,
            "rockstar" => GameCategory.Rockstar, "playstation" => GameCategory.PlayStation,
            "denuvo" => GameCategory.Denuvo,
            _ => GameCategory.Other
        };
        var matching = _items.Where(item =>
            (steam ? SteamSharingCategories.Matches(item.Entry, category) :
                !item.Entry.IsSteamType && (category == "all" || item.Entry.Category == categoryEnum)) &&
            (steam || (item.Entry.IsPremium ? premium : standard)) &&
            (query.Length == 0 || item.SearchText.Contains(query, StringComparison.Ordinal))).ToArray();
        var paginated = category == SteamSharingCategories.AccountId;
        IEnumerable<Item> ordered = matching;
        if (paginated && query.Length == 0)
            ordered = matching.OrderBy(item => item.Entry.IsAppIdOnly)
                .ThenBy(item => ShuffleKey(item.Entry.AppId, daySeed)).ThenBy(item => item.Entry.AppId);
        else if (steam)
            ordered = matching.OrderBy(item => item.Entry.IsAppIdOnly); // preserve alphabetical order within each group
        if (!paginated)
            return new(ordered.Select(item => item.Entry).ToArray(), matching.Length, 1, 1);
        var pages = Math.Max(1, (int)Math.Ceiling(matching.Length / (double)pageSize));
        page = Math.Clamp(page, 1, pages);
        return new(ordered.Skip((page - 1) * pageSize).Take(pageSize).Select(item => item.Entry).ToArray(),
            matching.Length, page, pages);
    }

    // Same deterministic daily mixing as the Games catalogue; independent of page size.
    private static ulong ShuffleKey(int appId, int daySeed)
    {
        var value = (uint)appId ^ ((ulong)(uint)daySeed << 32);
        value += 0x9E3779B97F4A7C15UL;
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }
}

public sealed record BypassListingPage(IReadOnlyList<FixEntry> Items, int TotalCount, int Page, int TotalPages);
