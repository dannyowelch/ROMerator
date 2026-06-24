using ROMerator.Data;

namespace ROMerator.Core.Tests;

public class SlugHelperTests
{
    [Theory]
    [InlineData("Nintendo NES", "nintendo-nes")]
    [InlineData("Microsoft XBOX 360", "microsoft-xbox-360")]
    [InlineData("NEC TurboGrafx-CD", "nec-turbografx-cd")]
    [InlineData("Sony Playstation", "sony-playstation")]
    public void FromName_creates_expected_slug(string name, string expected)
    {
        Assert.Equal(expected, SlugHelper.FromName(name));
    }
}
