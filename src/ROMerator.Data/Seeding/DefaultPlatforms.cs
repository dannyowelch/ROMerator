namespace ROMerator.Data.Seeding;

public readonly record struct DefaultPlatform(string Name, string EsDeFolderName);

public static class DefaultPlatforms
{
    /// <summary>
    /// Default platforms with ES-DE ROM folder names as slugs.
    /// See https://gitlab.com/es-de/emulationstation-de/-/blob/master/resources/systems/unix/es_systems.xml
    /// </summary>
    public static IReadOnlyList<DefaultPlatform> Platforms { get; } =
    [
        new("Arcade", "arcade"),
        new("Atari 2600", "atari2600"),
        new("Atari 5200", "atari5200"),
        new("Atari 7800", "atari7800"),
        new("Atari Lynx", "atarilynx"),
        new("Commodore 64", "c64"),
        new("Commodore Amiga", "amiga"),
        new("Game and Watch", "gameandwatch"),
        new("GCE Vectrex", "vectrex"),
        new("Magnavox Odyssey 2", "odyssey2"),
        new("Microsoft XBOX", "xbox"),
        new("Microsoft XBOX 360", "xbox360"),
        new("MS-DOS", "dos"),
        new("NEC TurboGrafx 16", "tg16"),
        new("NEC TurboGrafx-CD", "tg-cd"),
        new("Nintendo 3DS", "n3ds"),
        new("Nintendo 64", "n64"),
        new("Nintendo DS", "nds"),
        new("Nintendo Game Boy", "gb"),
        new("Nintendo Game Boy Advance", "gba"),
        new("Nintendo Game Boy Color", "gbc"),
        new("Nintendo GameCube", "gc"),
        new("Nintendo NES", "nes"),
        new("Nintendo SNES", "snes"),
        new("Nintendo Switch", "switch"),
        new("Nintendo Virtual Boy", "virtualboy"),
        new("Nintendo Wii", "wii"),
        new("Nintendo Wii U", "wiiu"),
        new("Panasonic 3DO", "3do"),
        new("Phillips CD-i", "cdimono1"),
        new("ScummVM", "scummvm"),
        new("Sega 32X", "sega32x"),
        new("Sega CD", "segacd"),
        new("Sega Dreamcast", "dreamcast"),
        new("Sega Game Gear", "gamegear"),
        new("Sega Genesis", "genesis"),
        new("Sega Master System", "mastersystem"),
        new("Sega Saturn", "saturn"),
        new("SNK Neo Geo", "neogeo"),
        new("Sony Playstation", "psx"),
        new("Sony Playstation 2", "ps2"),
        new("Sony Playstation 3", "ps3"),
        new("Sony PSP", "psp")
    ];
}
