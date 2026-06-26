using ROMerator.Core.Scanning;

namespace ROMerator.Core.Tests;

public class SystemInfoParserTests
{
    [Fact]
    public void TryParseExtensions_reads_supported_extension_block()
    {
        const string content = """
            System name:
            dos

            Full system name:
            DOS (PC)

            Supported file extensions:
            .bat .BAT .com .COM .exe .EXE .iso .ISO .7z .7Z .zip .ZIP

            Launch command:
            %EMULATOR_RETROARCH% %ROM%
            """;

        Assert.True(SystemInfoParser.TryParseExtensions(content, out var extensions));
        Assert.Equal(["bat", "com", "exe", "iso"], extensions);
    }

    [Fact]
    public void TryParseExtensions_returns_false_when_header_missing()
    {
        Assert.False(SystemInfoParser.TryParseExtensions("System name:\ndos", out var extensions));
        Assert.Empty(extensions);
    }
}
