using E3A.Domain.Engineers;
using FluentAssertions;
using Xunit;

namespace E3A.Tests.Engineers;

public sealed class EngineerSlugGeneratorTests
{
    [Fact]
    public void Generate_ShouldReturnKebabCaseSlug_WhenDisplayNameHasMixedCaseAndSpaces()
    {
        var slug = EngineerSlugGenerator.Generate("Dive Backend Engineer");

        slug.Should().Be("dive-backend-engineer");
    }

    [Theory]
    [InlineData("  .NET  DDD/CQRS Engineer! ", "net-ddd-cqrs-engineer")]
    [InlineData("--Hello--", "hello")]
    [InlineData("a@@@b", "a-b")]
    public void Generate_ShouldCollapseAndTrimSeparators_WhenDisplayNameHasPunctuation(string displayName, string expectedSlug)
    {
        var slug = EngineerSlugGenerator.Generate(displayName);

        slug.Should().Be(expectedSlug);
    }

    [Fact]
    public void Generate_ShouldDropNonAsciiCharacters_WhenDisplayNameIsNotEnglish()
    {
        var slug = EngineerSlugGenerator.Generate("مهندس Backend");

        slug.Should().Be("backend");
    }

    [Fact]
    public void Generate_ShouldTruncateToMaxLength_WhenDisplayNameIsTooLong()
    {
        var slug = EngineerSlugGenerator.Generate(new string('a', 150));

        slug.Should().HaveLength(Engineer.SlugMaxLength);
        slug.Should().NotEndWith("-");
    }
}
