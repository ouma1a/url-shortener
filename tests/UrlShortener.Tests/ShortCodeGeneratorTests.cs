using UrlShortener.Api.Services;

namespace UrlShortener.Tests;

public class ShortCodeGeneratorTests
{
    private readonly ShortCodeGenerator _generator = new();

    [Theory]
    [InlineData(5)]
    [InlineData(7)]
    [InlineData(12)]
    public void Generate_ProducesCodeOfRequestedLength(int length)
    {
        Assert.Equal(length, _generator.Generate(length).Length);
    }

    [Fact]
    public void Generate_UsesOnlyBase62Characters()
    {
        var code = _generator.Generate(64);
        Assert.All(code, c => Assert.True(char.IsLetterOrDigit(c)));
    }

    [Fact]
    public void Generate_IsEffectivelyUnique()
    {
        var codes = Enumerable.Range(0, 1000).Select(_ => _generator.Generate(7)).ToHashSet();
        Assert.Equal(1000, codes.Count); // no collisions across 1000 length-7 codes
    }

    [Fact]
    public void Generate_RejectsNonPositiveLength()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _generator.Generate(0));
    }
}
