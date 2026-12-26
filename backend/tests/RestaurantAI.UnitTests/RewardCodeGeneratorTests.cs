using RestaurantAI.Infrastructure.Services;

namespace RestaurantAI.UnitTests;

public sealed class RewardCodeGeneratorTests
{
    private static readonly char[] ForbiddenChars = ['0', 'O', '1', 'I', 'L'];

    [Fact]
    public void GenerateCode_WithoutPrefix_ProducesEightUnambiguousCharacters()
    {
        var generator = new RewardCodeGenerator();

        var code = generator.GenerateCode();

        Assert.Equal(8, code.Length);
        Assert.All(code, ch => Assert.Contains(ch, RewardCodeGenerator.Alphabet));
        Assert.DoesNotContain(code, ch => ForbiddenChars.Contains(ch));
    }

    [Fact]
    public void GenerateCode_WithPrefixContainingAmbiguousCharacters_SanitizesAndFormatsCorrectly()
    {
        var generator = new RewardCodeGenerator();

        var code = generator.GenerateCode("olive-10");

        var parts = code.Split('-');
        Assert.Equal(2, parts.Length);
        Assert.Equal("VE", parts[0]);
        Assert.Equal(8, parts[1].Length);
        Assert.DoesNotContain(code, ch => ForbiddenChars.Contains(ch));
    }

    [Fact]
    public void GenerateCode_ProducesUniqueCodesAcrossBatch()
    {
        var generator = new RewardCodeGenerator();
        var codes = new HashSet<string>(StringComparer.Ordinal);

        for (var i = 0; i < 500; i++)
        {
            Assert.True(codes.Add(generator.GenerateCode("bistro")));
        }
    }
}
