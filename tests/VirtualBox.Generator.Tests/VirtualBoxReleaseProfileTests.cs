using System;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxReleaseProfileTests
{
    [Theory]
    [InlineData("6.1.4", 6, 1, 4, "VirtualBox.Interop.V6_1_4", "d0a0163f-e254-4e5b-a1f2-011cf991c38d")]
    [InlineData("7.0.6", 7, 0, 6, "VirtualBox.Interop.V7_0_6", "7682d5eb-f00e-44f1-8ca2-99d08b1cd607")]
    [InlineData("7.1.8", 7, 1, 8, "VirtualBox.Interop.V7_1_8", "d644ad1e-c501-4fc7-9ab6-aa6d763bc540")]
    [InlineData("7.2.4", 7, 2, 4, "VirtualBox.Interop.V7_2_24", "2ce10519-3c09-45d8-a12d-e887786146b7")]
    [InlineData("7.2.24", 7, 2, 24, "VirtualBox.Interop.V7_2_24", "2ce10519-3c09-45d8-a12d-e887786146b7")]
    [InlineData("7.2.24r175303", 7, 2, 24, "VirtualBox.Interop.V7_2_24", "2ce10519-3c09-45d8-a12d-e887786146b7")]
    public void Resolve_SelectsThePinnedProfile(string version, int major, int minor, int patch, string interopNamespace, string interfaceId)
    {
        var profile = VirtualBoxReleaseProfile.Resolve(version);
        Assert.Equal(major, profile.Major);
        Assert.Equal(minor, profile.Minor);
        Assert.Equal(patch, profile.Patch);
        Assert.Equal(interopNamespace, profile.InteropNamespace);
        Assert.Equal(Guid.Parse(interfaceId), profile.VirtualBoxInterfaceId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Resolve_RejectsMissingVersions(string? version)
    {
        Assert.Throws<ArgumentException>(() => VirtualBoxReleaseProfile.Resolve(version!));
    }

    [Theory]
    [InlineData("not-a-version")]
    [InlineData("7.2")]
    public void Resolve_RejectsMalformedVersions(string version)
    {
        Assert.Throws<FormatException>(() => VirtualBoxReleaseProfile.Resolve(version));
    }

    [Fact]
    public void Resolve_RejectsUnpinnedApiFamilies()
    {
        Assert.Throws<NotSupportedException>(() => VirtualBoxReleaseProfile.Resolve("7.3.0"));
    }
}
