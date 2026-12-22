using System;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxReleaseProfileStrictParsingTests
{
    [Theory]
    [InlineData("7.2.24-preview")]
    [InlineData("7.2.24anything")]
    [InlineData("7.2.24r")]
    [InlineData("7.2.24r175303extra")]
    [InlineData("v7.2.24")]
    [InlineData("7.2.24.1")]
    public void Resolve_RejectsMalformedSuffixes(string version)
    {
        Assert.Throws<FormatException>(() => VirtualBoxReleaseProfile.Resolve(version));
    }

    [Theory]
    [InlineData("7.2.24r175303")]
    [InlineData("7.2.24R175303")]
    public void Resolve_AcceptsInstallerRevisionSuffix(string version)
    {
        var profile = VirtualBoxReleaseProfile.Resolve(version);
        Assert.Equal(7, profile.Major);
        Assert.Equal(2, profile.Minor);
        Assert.Equal(24, profile.Patch);
    }
}
