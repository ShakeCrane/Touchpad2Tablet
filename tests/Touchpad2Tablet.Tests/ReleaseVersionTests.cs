using Touchpad2Tablet.Core.Update;
using Xunit;

namespace Touchpad2Tablet.Tests;

public class ReleaseVersionTests
{
    private static readonly Version Running = new(1, 1, 1, 0);

    [Theory]
    [InlineData("v1.1.2", true)]
    [InlineData("1.1.2", true)]
    [InlineData("v1.2.0", true)]
    [InlineData("v2.0.0", true)]
    [InlineData("v1.1.1", false)]
    [InlineData("v1.1.0", false)]
    [InlineData("v1.0.14", false)]
    [InlineData("v1.1", false)]
    public void ComparesPublishedTagsAgainstTheRunningBuild(string tag, bool expected)
    {
        Assert.Equal(expected, ReleaseVersion.IsNewer(tag, Running));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("latest")]
    [InlineData("v")]
    [InlineData("v1")]
    [InlineData("release-1.2.0")]
    public void UnparsableTagsNeverPrompt(string? tag)
    {
        Assert.False(ReleaseVersion.IsNewer(tag, Running));
    }

    [Fact]
    public void APrereleaseSuffixIsIgnoredRatherThanMisparsed()
    {
        // "v1.2.0-beta.1" is newer than 1.1.1; treating the suffix as part of the number would break it.
        Assert.True(ReleaseVersion.IsNewer("v1.2.0-beta.1", Running));
        Assert.False(ReleaseVersion.IsNewer("v1.1.1-beta.1", Running));
    }

    [Fact]
    public void FormatsWithoutTheRevisionPart()
    {
        Assert.Equal("1.1.1", ReleaseVersion.Format(new Version(1, 1, 1, 0)));
        Assert.Equal("2.0.0", ReleaseVersion.Format(new Version(2, 0, 0, 523)));
    }
}
