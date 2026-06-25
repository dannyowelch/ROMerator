using ROMerator.Data;
using ROMerator.Data.Entities;

namespace ROMerator.Core.ScanLocations;

public static class PlatformFolderMatcher
{
    private static readonly Dictionary<string, string> KnownFolderAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ps1"] = "psx",
        ["playstation"] = "psx",
        ["playstation1"] = "psx",
        ["sony playstation"] = "psx",
        ["ps2"] = "ps2",
        ["playstation2"] = "ps2",
        ["sony playstation 2"] = "ps2",
        ["ps3"] = "ps3",
        ["playstation3"] = "ps3",
        ["sony playstation 3"] = "ps3",
        ["megadrive"] = "genesis",
        ["mega-drive"] = "genesis",
        ["mega drive"] = "genesis",
        ["sega genesis"] = "genesis",
        ["md"] = "genesis",
        ["sms"] = "mastersystem",
        ["sega master system"] = "mastersystem",
        ["gg"] = "gamegear",
        ["game-gear"] = "gamegear",
        ["sega game gear"] = "gamegear",
        ["famicom"] = "nes",
        ["fc"] = "nes",
        ["nintendo nes"] = "nes",
        ["nintendo entertainment system"] = "nes",
        ["sfc"] = "snes",
        ["super nintendo"] = "snes",
        ["nintendo snes"] = "snes",
        ["gcn"] = "gc",
        ["gamecube"] = "gc",
        ["nintendo gamecube"] = "gc",
        ["n64"] = "n64",
        ["nintendo 64"] = "n64",
        ["nds"] = "nds",
        ["nintendo ds"] = "nds",
        ["n3ds"] = "n3ds",
        ["nintendo 3ds"] = "n3ds",
        ["gba"] = "gba",
        ["nintendo game boy advance"] = "gba",
        ["gbc"] = "gbc",
        ["nintendo game boy color"] = "gbc",
        ["gb"] = "gb",
        ["nintendo game boy"] = "gb",
        ["mame"] = "arcade",
        ["fba"] = "arcade",
        ["ms-dos"] = "dos",
        ["ms dos"] = "dos",
        ["3do interactive multiplayer"] = "3do",
        ["panasonic 3do"] = "3do",
        ["phillips cd-i"] = "cdimono1",
        ["philips cd-i"] = "cdimono1",
        ["cd-i"] = "cdimono1",
        ["nec turbografx 16"] = "tg16",
        ["nec turbografx-cd"] = "tg-cd",
        ["pc engine"] = "tg16",
        ["snk neo geo"] = "neogeo",
        ["neo geo"] = "neogeo",
        ["sony psp"] = "psp",
        ["sega dreamcast"] = "dreamcast",
        ["sega saturn"] = "saturn",
        ["sega cd"] = "segacd",
        ["sega 32x"] = "sega32x",
        ["nintendo wii u"] = "wiiu",
        ["nintendo wii"] = "wii",
        ["nintendo switch"] = "switch",
        ["nintendo virtual boy"] = "virtualboy",
        ["microsoft xbox"] = "xbox",
        ["microsoft xbox 360"] = "xbox360",
        ["commodore 64"] = "c64",
        ["commodore amiga"] = "amiga",
        ["magnavox odyssey 2"] = "odyssey2",
        ["gce vectrex"] = "vectrex",
        ["game and watch"] = "gameandwatch"
    };

    public static PlatformMatchResult? Match(string folderName, IReadOnlyList<Platform> platforms)
    {
        if (string.IsNullOrWhiteSpace(folderName) || platforms.Count == 0)
        {
            return null;
        }

        var lookup = BuildSlugLookup(platforms);
        var trimmedFolder = folderName.Trim();
        var normalizedFolder = NormalizeFolderName(trimmedFolder);
        var slugifiedFolder = SlugHelper.FromName(trimmedFolder);
        var compactFolder = RemoveSeparators(normalizedFolder);

        if (TryMatchSlug(normalizedFolder, lookup, "ES-DE folder name", out var matched))
        {
            return matched;
        }

        if (TryMatchPlatformName(trimmedFolder, platforms, "platform name", out matched))
        {
            return matched;
        }

        if (TryMatchSlug(slugifiedFolder, lookup, "slugified folder name", out matched))
        {
            return matched;
        }

        if (TryMatchCompactSlug(compactFolder, platforms, "compact folder name", out matched))
        {
            return matched;
        }

        if (TryMatchCompactPlatformName(compactFolder, platforms, "compact platform name", out matched))
        {
            return matched;
        }

        if (KnownFolderAliases.TryGetValue(normalizedFolder, out var aliasSlug)
            && TryMatchSlug(aliasSlug, lookup, "known folder alias", out matched))
        {
            return matched;
        }

        return MatchByUniqueSlugPrefix(compactFolder, platforms);
    }

    private static Dictionary<string, Platform> BuildSlugLookup(IReadOnlyList<Platform> platforms)
    {
        var lookup = new Dictionary<string, Platform>(StringComparer.OrdinalIgnoreCase);
        foreach (var platform in platforms)
        {
            lookup.TryAdd(platform.Slug, platform);
            lookup.TryAdd(SlugHelper.FromName(platform.Name), platform);
        }

        return lookup;
    }

    private static bool TryMatchSlug(
        string slug,
        IReadOnlyDictionary<string, Platform> lookup,
        string reason,
        out PlatformMatchResult? result)
    {
        if (!string.IsNullOrWhiteSpace(slug) && lookup.TryGetValue(slug, out var platform))
        {
            result = new PlatformMatchResult(platform, reason);
            return true;
        }

        result = null;
        return false;
    }

    private static bool TryMatchPlatformName(
        string folderName,
        IReadOnlyList<Platform> platforms,
        string reason,
        out PlatformMatchResult? result)
    {
        foreach (var platform in platforms)
        {
            if (string.Equals(platform.Name, folderName, StringComparison.OrdinalIgnoreCase))
            {
                result = new PlatformMatchResult(platform, reason);
                return true;
            }
        }

        result = null;
        return false;
    }

    private static bool TryMatchCompactSlug(
        string compactFolder,
        IReadOnlyList<Platform> platforms,
        string reason,
        out PlatformMatchResult? result)
    {
        foreach (var platform in platforms)
        {
            if (RemoveSeparators(platform.Slug) == compactFolder)
            {
                result = new PlatformMatchResult(platform, reason);
                return true;
            }
        }

        result = null;
        return false;
    }

    private static bool TryMatchCompactPlatformName(
        string compactFolder,
        IReadOnlyList<Platform> platforms,
        string reason,
        out PlatformMatchResult? result)
    {
        foreach (var platform in platforms)
        {
            if (RemoveSeparators(platform.Name) == compactFolder)
            {
                result = new PlatformMatchResult(platform, reason);
                return true;
            }
        }

        result = null;
        return false;
    }

    private static PlatformMatchResult? MatchByUniqueSlugPrefix(string compactFolder, IReadOnlyList<Platform> platforms)
    {
        Platform? match = null;

        foreach (var platform in platforms)
        {
            var compactSlug = RemoveSeparators(platform.Slug);
            if (compactSlug.Length < 3 || !compactFolder.StartsWith(compactSlug, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (match is not null)
            {
                return null;
            }

            match = platform;
        }

        return match is null ? null : new PlatformMatchResult(match, "folder name prefix");
    }

    private static string NormalizeFolderName(string folderName) =>
        folderName.Trim().ToLowerInvariant();

    private static string RemoveSeparators(string value) =>
        value.Replace("-", string.Empty, StringComparison.Ordinal)
            .Replace("_", string.Empty, StringComparison.Ordinal)
            .Replace(" ", string.Empty, StringComparison.Ordinal);
}

public sealed record PlatformMatchResult(Platform Platform, string Reason);
