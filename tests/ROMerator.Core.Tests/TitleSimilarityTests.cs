using ROMerator.Core.Collection;

namespace ROMerator.Core.Tests;

public class TitleSimilarityTests
{
    [Theory]
    [InlineData("Super Mario Bros", "Super Mario Bros (U) [!]", true)]
    [InlineData("Amidar", "Amidar (USA)", true)]
    [InlineData("Amidar", "Amidar (Europe)", true)]
    [InlineData("Alien", "Alien (USA)", true)]
    [InlineData("Armor Ambush", "Armor Ambush (1982)(Activision)(US)[!]", true)]
    [InlineData("Asterix", "Asterix (Europe)", true)]
    [InlineData("Alien", "Alien 2", false)]
    [InlineData("Alien", "Alien II", false)]
    [InlineData("Alien Greed", "Alien Greed 2", false)]
    [InlineData("Alien", "Alien Greed", false)]
    [InlineData("Super Mario Bros", "Super Mario Bros 2", false)]
    [InlineData("Super Mario Bros II", "Super Mario Bros 2", true)]
    [InlineData("Castlevania", "Contra", false)]
    public void AreSimilar_detects_title_variants_without_series_or_sequel_false_positives(
        string left,
        string right,
        bool expected)
    {
        Assert.Equal(expected, TitleSimilarity.AreSimilar(left, right));
    }

    [Fact]
    public void Parse_extracts_trailing_sequel_numbers()
    {
        Assert.Equal(new TitleParts("super mario bros", "2"), TitleSimilarity.Parse("Super Mario Bros 2"));
        Assert.Equal(new TitleParts("super mario bros", "2"), TitleSimilarity.Parse("Super Mario Bros II"));
        Assert.Equal(new TitleParts("alien greed", null), TitleSimilarity.Parse("Alien Greed"));
    }

    [Fact]
    public void Normalize_strips_tags_from_title()
    {
        Assert.Equal("super mario bros", TitleSimilarity.Normalize("Super Mario Bros (U) [!]"));
        Assert.Equal("amidar", TitleSimilarity.Normalize("Amidar (USA)"));
        Assert.Equal("armor ambush", TitleSimilarity.Normalize("Armor Ambush (1982)(Activision)(US)[!]"));
    }
}
