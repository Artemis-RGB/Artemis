namespace Artemis.Core.Tests.Utilities;

public class VersionUtilitiesTests
{
    [Theory]
    [InlineData("1.2026.1215.1", "1.2026.1215.1")]
    [InlineData("1.2026.1215.1-feature-rgbnet-4", "1.2026.1215.1")]
    [InlineData("1.2026.1215.1-feature/rgbnet-4", "1.2026.1215.1")]
    [InlineData("1.2026.1215.1+abcdef", "1.2026.1215.1")]
    [InlineData(" 1.2026.1215.1 ", "1.2026.1215.1")]
    [InlineData("1.2", "1.2")]
    public void TryParseNumeric_IgnoresPrereleaseSuffixesAndBuildMetadata(string version, string expected)
    {
        VersionUtilities.TryParseNumeric(version, out Version? result).ShouldBeTrue();
        result.ShouldBe(Version.Parse(expected));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("local")]
    [InlineData("-feature-x")]
    [InlineData("1")]
    public void TryParseNumeric_FailsWithoutANumericVersion(string? version)
    {
        VersionUtilities.TryParseNumeric(version, out Version? result).ShouldBeFalse();
        result.ShouldBeNull();
    }

    [Theory]
    [InlineData("1.2026.1215.1", "1.2026.1215.1", true)]
    [InlineData("1.2026.1215.2", "1.2026.1215.1", true)]
    [InlineData("1.2026.1214.9", "1.2026.1215.1", false)]
    [InlineData("1.2026.1215.1-feature-rgbnet-4", "1.2026.1215.1", true)]
    [InlineData("1.2026.1215.1-feature-rgbnet-4", "1.2026.1216.1", false)]
    [InlineData("local", "9.9999.9999.9", true)]
    [InlineData("not a version", "1.2026.1215.1", true)]
    public void MeetsMinimumVersion_ComparesTheNumericPartOfTheVersion(string current, string minimum, bool expected)
    {
        VersionUtilities.MeetsMinimumVersion(current, Version.Parse(minimum)).ShouldBe(expected);
        VersionUtilities.MeetsMinimumVersion(current, minimum).ShouldBe(expected);
    }

    [Fact]
    public void MeetsMinimumVersion_WithoutAMinimumIsAlwaysMet()
    {
        VersionUtilities.MeetsMinimumVersion("1.2026.1215.1-feature-x", (Version?) null).ShouldBeTrue();
        VersionUtilities.MeetsMinimumVersion("1.2026.1215.1-feature-x", (string?) null).ShouldBeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("soon")]
    public void MeetsMinimumVersion_IgnoresAMinimumThatIsNotAVersion(string minimum)
    {
        VersionUtilities.MeetsMinimumVersion("1.2026.1215.1", minimum).ShouldBeTrue();
    }

    [Theory]
    [InlineData("1.2026.1215.1-feature-x", "1.2026.1215.0-feature-x", true)]
    [InlineData("1.2026.1215.0-feature-x", "1.2026.1215.1-feature-y", false)]
    public void MeetsMinimumVersion_AcceptsSuffixesOnTheMinimumToo(string current, string minimum, bool expected)
    {
        VersionUtilities.MeetsMinimumVersion(current, minimum).ShouldBe(expected);
    }
}
